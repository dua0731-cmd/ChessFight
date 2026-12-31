using System;
using System.Collections.Generic;
using ChessFight.Game;
using UnityEngine;
using UnityEngine.Rendering;
using Random = UnityEngine.Random;
using C = ChessFight.RagdollLab.QueenChainTuning;
using Kit = ChessFight.RagdollLab.SkillInkKit;

namespace ChessFight.RagdollLab
{
    /// <summary>
    /// R1252: what the queen's combo is clothed in, the royal procession (dy 2026-12-31 11:12 KST, "이펙트는 왕실 행차로 가자"): the red carpet
    /// that is rolled out down her lane and swept along with her, the great chessboard that lies hidden in the floor, eight carpets run out
    /// as the star of a queen's eight ways, crowns, gold paper. Each of them is drawn from the movement's own time, so a hit stop holds
    /// it too.
    /// </summary>
    public partial class PawnRushSkillFx
    {
        Material qcIvory, qcEbony, qcFrame, qcGold, qcPit;

        void EnsureQcRoyal()
        {
            EnsureQbLooks();
            if (qcIvory != null) return;
            qcIvory = LitMaterials.NewLit(new Color(0.92f, 0.86f, 0.74f), 0.45f, 0f);
            qcEbony = LitMaterials.NewLit(new Color(0.16f, 0.055f, 0.06f), 0.5f, 0f);
            qcFrame = LitMaterials.NewLit(new Color(0.34f, 0.03f, 0.055f), 0.5f, 0f);
            qcGold = LitMaterials.NewLit(new Color(1f, 0.66f, 0.16f), 0.6f, 0.35f);
            qcGold.EnableKeyword("_EMISSION");
            qcGold.SetColor("_EmissionColor", new Color(0.20f, 0.10f, 0.01f));
            qcPit = LitMaterials.NewLit(new Color(0.07f, 0.035f, 0.035f), 0.1f, 0f);
            foreach (var m in new[] { qcIvory, qcEbony, qcFrame, qcGold, qcPit }) m.hideFlags = HideFlags.HideAndDontSave;
        }

        void DestroyQcRoyal()
        {
            foreach (var m in new[] { qcIvory, qcEbony, qcFrame, qcGold, qcPit }) if (m != null) Destroy(m);
        }

        // ---------------------------------------------------------------- small shapes in one mesh

        /// <summary>Boxes and flat pieces with hard edges, one list of triangles for each material.</summary>
        sealed class QcShapes
        {
            readonly List<Vector3> v = new List<Vector3>(), n = new List<Vector3>();
            readonly List<Vector2> uv = new List<Vector2>();
            readonly List<int>[] tri;

            public QcShapes(int materials)
            {
                tri = new List<int>[materials];
                for (int i = 0; i < materials; i++) tri[i] = new List<int>();
            }

            public void Face(int m, Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector2 uvA, Vector2 uvC)
            {
                int i = v.Count;
                Vector3 up = Vector3.Cross(b - a, c - a).normalized;
                v.AddRange(new[] { a, b, c, d });
                n.AddRange(new[] { up, up, up, up });
                uv.AddRange(new[] { uvA, new Vector2(uvA.x, uvC.y), uvC, new Vector2(uvC.x, uvA.y) });
                tri[m].AddRange(new[] { i, i + 1, i + 2, i, i + 2, i + 3 });
            }

            public void Triangle(int m, Vector3 a, Vector3 b, Vector3 c)
            {
                int i = v.Count;
                Vector3 up = Vector3.Cross(b - a, c - a).normalized;
                v.AddRange(new[] { a, b, c });
                n.AddRange(new[] { up, up, up });
                uv.AddRange(new[] { Vector2.zero, Vector2.up, Vector2.one });
                tri[m].AddRange(new[] { i, i + 1, i + 2 });
            }

            public void Box(int m, Vector3 c, Vector3 size)
            {
                Vector3 h = size * 0.5f;
                foreach (var side in new[] { Vector3.up, Vector3.down, Vector3.left, Vector3.right, Vector3.forward, Vector3.back })
                {
                    Vector3 s = Mathf.Abs(side.y) > 0.5f ? Vector3.right : Vector3.up, t = Vector3.Cross(side, s);
                    Vector3 o = c + Vector3.Scale(side, h), p = Vector3.Scale(s, h), q = Vector3.Scale(t, h);
                    Face(m, o - p - q, o + p - q, o + p + q, o - p + q, Vector2.zero, Vector2.one);
                }
            }

            public Mesh Build(string name)
            {
                var o = new Mesh { name = name, hideFlags = HideFlags.HideAndDontSave };
                o.SetVertices(v);
                o.SetNormals(n);
                o.SetUVs(0, uv);
                o.subMeshCount = tri.Length;
                for (int i = 0; i < tri.Length; i++) o.SetTriangles(tri[i], i);
                o.RecalculateBounds();
                return o;
            }
        }

        static GameObject QcObject(string name, Transform under, Mesh mesh, bool shadow, params Material[] m)
        {
            var go = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
            go.transform.SetParent(under, false);
            go.GetComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.GetComponent<MeshRenderer>();
            r.sharedMaterials = m;
            r.shadowCastingMode = shadow ? ShadowCastingMode.TwoSided : ShadowCastingMode.Off;
            return go;
        }

        /// <summary>The floor's height at every place of a cloth, a little before an edge already as high as beyond it.</summary>
        static float[,] QcFloors(int na, int nc, Func<int, int, Vector3> place, float first)
        {
            var raw = new float[na + 1, nc + 1];
            for (int i = 0; i <= na; i++)
                for (int j = 0; j <= nc; j++)
                {
                    Vector3 p = place(i, j);
                    p.y = (i > 0 ? raw[i - 1, j] : first) + 1.6f;
                    raw[i, j] = QbGround(p, 4.2f, out var at, out _) ? at.y : i > 0 ? raw[i - 1, j] : first;
                }
            var high = new float[na + 1, nc + 1];
            for (int i = 0; i <= na; i++)
                for (int j = 0; j <= nc; j++)
                {
                    float y = raw[i, j];
                    for (int x = Mathf.Max(0, i - 1); x <= Mathf.Min(na, i + 1); x++)
                        for (int z = Mathf.Max(0, j - 1); z <= Mathf.Min(nc, j + 1); z++) y = Mathf.Max(y, raw[x, z]);
                    high[i, j] = y;
                }
            return high;
        }

        // ---------------------------------------------------------------- gold paper

        static readonly Color[] QcPapers = { new Color(1f, 0.60f, 0.08f), new Color(1f, 0.70f, 0.18f), new Color(0.80f, 0.05f, 0.09f), new Color(0.98f, 0.95f, 0.86f), new Color(0.62f, 0.03f, 0.07f) };

        void QcPaper(QcShow a, Vector3 p, Vector3 v, float life, float floor, float size = 1f) =>
            a.Paper(this).Add(p, v, QcPapers[Random.Range(0, QcPapers.Length)], Random.Range(0.08f, 0.15f) * size, life, 1.8f, 5f, Random.Range(0.5f, 0.85f), floor);

        void QcPaperBurst(QcShow a, Vector3 at, int n, float outMin, float outMax, float upMin, float upMax, float spread, float size = 1f)
        {
            if (hush) return;
            for (int i = 0; i < n; i++)
            {
                Vector3 way = Quaternion.Euler(0f, Random.Range(0f, 360f), 0f) * Vector3.forward;
                QcPaper(a, at + way * (spread * Random.value) + Vector3.up * 0.15f, way * Random.Range(outMin, outMax) + Vector3.up * Random.Range(upMin, upMax), Random.Range(1.4f, 2.6f), at.y, size);
            }
        }

        // ---------------------------------------------------------------- 1: the red carpet down her lane

        sealed class QcLane
        {
            const int NA = 64, NC = 8;
            /// <summary>Half as wide as whom she sweeps along.</summary>
            const float Wide = 1.75f, Behind = 0.35f, Folds = 6f;
            readonly PawnRushSkillFx o;
            readonly Vector3 from, dir, right;
            readonly float len, end;
            readonly float[,] high;
            readonly Vector3[] v = new Vector3[(NA + 1) * (NC + 1)];
            readonly Mesh mesh;
            readonly GameObject go;
            readonly Kit.Prop roll;
            float turned, was;
            /// <summary>How far down it she goes.</summary>
            public readonly float Far;

            public QcLane(PawnRushSkillFx o, Vector3 home, Vector3 dir, float far)
            {
                this.o = o;
                Far = far;
                this.dir = dir;
                right = Vector3.Cross(Vector3.up, dir);
                from = home - dir * Behind;
                end = far + C.DashFront + 0.6f;
                len = end + Behind;
                high = QcFloors(NA, NC, (i, j) => from + dir * (len * i / NA) + right * (Wide * (2f * j / NC - 1f)), home.y);
                mesh = new Mesh { name = "Queen's lane", hideFlags = HideFlags.HideAndDontSave };
                mesh.MarkDynamic();
                var uv = new Vector2[v.Length];
                var tri = new List<int>();
                for (int i = 0; i <= NA; i++)
                    for (int j = 0; j <= NC; j++)
                    {
                        uv[i * (NC + 1) + j] = new Vector2((float)j / NC, len * i / NA / (2f * Wide * 2f / 3f));
                        if (i == NA || j == NC) continue;
                        int k = i * (NC + 1) + j;
                        tri.AddRange(new[] { k, k + NC + 1, k + 1, k + 1, k + NC + 1, k + NC + 2 });
                    }
                mesh.vertices = v;
                mesh.uv = uv;
                mesh.triangles = tri.ToArray();
                go = QcObject("Queen's lane", o.root, mesh, true, o.qbCarpetMat);
                roll = o.QbPart(o.meshQbRoll, new Color(0.52f, 0.02f, 0.05f), "Carpet roll", o.RealPolishMaterial(), o.root);
                Lay(0f, 0f, 0f);
            }

            float High(float l, int j)
            {
                float g = Mathf.Clamp(l / len, 0f, 1f) * NA;
                int i = Mathf.Min((int)g, NA - 1);
                return Mathf.Lerp(high[i, j], high[i + 1, j], g - i);
            }

            /// <summary><paramref name="open"/>: the share of it that is rolled out. <paramref name="swept"/>: she has come so far (m) and drives it
            /// before her in folds. <paramref name="gone"/> 0..1: it sinks together and is gone.</summary>
            public void Lay(float open, float swept, float gone)
            {
                float push = Mathf.Clamp01(swept / len), near = push * (len + 0.2f), last = len + 1.1f * push, deep = 0.62f * Mathf.Sqrt(push) * (1f - gone);
                for (int i = 0; i <= NA; i++)
                {
                    float share = (float)i / NA, l = Mathf.Min(len * share, len * open);
                    float at = Mathf.Lerp(l, Mathf.Lerp(Mathf.Min(near, last - 1.7f), last, share), Mathf.Clamp01(push * 6f));
                    if (gone > 0f) at = Mathf.Lerp(at, last, gone);
                    for (int j = 0; j <= NC; j++)
                    {
                        float c = 2f * j / NC - 1f, fold = 0.5f - 0.5f * Mathf.Cos((share * Folds + 0.13f * Mathf.Sin(c * 4f)) * Mathf.PI * 2f);
                        Vector3 p = from + dir * at + right * (c * Wide * (1f - 0.10f * push * fold));
                        p.y = High(at, j) + 0.025f + deep * fold * (0.75f + 0.25f * Mathf.Cos(c * 2.2f + share * 9f)) + 0.004f * share;
                        v[i * (NC + 1) + j] = p;
                    }
                }
                mesh.vertices = v;
                mesh.RecalculateNormals();
                mesh.RecalculateBounds();
                bool rolls = open > 0.001f && open < 0.995f && push <= 0f;
                roll.Show(rolls);
                if (!rolls) return;
                float r = Mathf.Lerp(0.30f, 0.10f, open), tip = len * open;
                turned += (tip - was) / r * Mathf.Rad2Deg;
                was = tip;
                Vector3 mid = from + dir * (tip + r * 0.5f);
                mid.y = High(tip, NC / 2) + r;
                roll.t.SetPositionAndRotation(mid, Quaternion.LookRotation(dir) * Quaternion.Euler(turned, 0f, 0f) * Quaternion.Euler(0f, 0f, 90f));
                roll.t.localScale = new Vector3(r, Wide * 2f, r);
            }

            /// <summary>Where on the floor that many metres down the lane is.</summary>
            public Vector3 On(float l, float side = 0f)
            {
                Vector3 p = from + dir * (l + Behind) + right * side;
                p.y = High(l + Behind, Mathf.Clamp(Mathf.RoundToInt((side / Wide + 1f) * 0.5f * NC), 0, NC));
                return p;
            }

            public void Destroy()
            {
                if (go != null) UnityEngine.Object.Destroy(go);
                if (mesh != null) UnityEngine.Object.Destroy(mesh);
                if (roll.t != null) UnityEngine.Object.Destroy(roll.t.gameObject);
            }
        }

        // ---------------------------------------------------------------- 2, 3: the great board in the floor

        sealed class QcBoard
        {
            const float Rest = 0.045f;
            readonly PawnRushSkillFx o;
            readonly Transform all, left, right;
            readonly GameObject pit, outline;
            readonly Mesh line;
            readonly Mesh[] mine;
            readonly Vector3 mid, up;
            readonly Quaternion turn;
            /// <summary>Its near edge is up so far, its halves are (degrees).</summary>
            public float Tilt { get; private set; }
            public float Fold { get; private set; }
            public bool Up { get; private set; }
            public Vector3 Mid => mid;
            public Vector3 Normal => up;
            public Quaternion Turn => turn;

            public QcBoard(PawnRushSkillFx o, Vector3 mid, Vector3 dir, Vector3 up)
            {
                this.o = o;
                this.mid = mid;
                this.up = up;
                turn = C.BoardTurn(dir, up);
                all = new GameObject("Queen's board").transform;
                all.SetParent(o.root, false);
                var one = Half(-1);
                var two = Half(1);
                left = QcObject("Left half", all, one, true, o.qcIvory, o.qcEbony, o.qcFrame, o.qcGold, o.qbCarpetMat).transform;
                right = QcObject("Right half", all, two, true, o.qcIvory, o.qcEbony, o.qcFrame, o.qcGold, o.qbCarpetMat).transform;
                var hole = new QcShapes(1);
                float w = C.Half + 0.14f;
                hole.Face(0, new Vector3(-w, 0f, -w), new Vector3(-w, 0f, w), new Vector3(w, 0f, w), new Vector3(w, 0f, -w), Vector2.zero, Vector2.one);
                var pitMesh = hole.Build("Queen's pit");
                pit = QcObject("Pit", o.root, pitMesh, false, o.qcPit);
                pit.transform.SetPositionAndRotation(mid + up * 0.012f, turn);
                line = new Mesh { name = "Queen's outline", hideFlags = HideFlags.HideAndDontSave };
                line.MarkDynamic();
                outline = QcObject("Outline", o.root, line, false, o.qcGold);
                outline.transform.SetPositionAndRotation(mid + up * 0.035f, turn);
                mine = new[] { one, two, pitMesh, line };
                all.gameObject.SetActive(false);
                pit.SetActive(false);
            }

            static Mesh Half(int s)
            {
                const float H = C.Half, Q = H / 4f;
                var m = new QcShapes(5);
                for (int i = 0; i < 4; i++)
                    for (int j = 0; j < 8; j++)
                        m.Box(((i + j + (s < 0 ? 1 : 0)) & 1) == 0 ? 0 : 1, new Vector3(s * (i + 0.5f) * Q, -0.05f, (j - 3.5f) * Q), new Vector3(Q, 0.10f, Q));
                m.Box(2, new Vector3(s * H * 0.5f, -0.16f, 0f), new Vector3(H + 0.16f, 0.12f, 2f * H + 0.32f));
                m.Box(2, new Vector3(s * (H + 0.08f), -0.09f, 0f), new Vector3(0.16f, 0.22f, 2f * H + 0.32f));
                m.Box(3, new Vector3(s * (H + 0.02f), -0.03f, 0f), new Vector3(0.05f, 0.10f, 2f * H + 0.08f));
                foreach (int e in new[] { -1, 1 })
                {
                    m.Box(2, new Vector3(s * H * 0.5f, -0.09f, e * (H + 0.08f)), new Vector3(H + 0.16f, 0.22f, 0.16f));
                    m.Box(3, new Vector3(s * H * 0.5f, -0.03f, e * (H + 0.02f)), new Vector3(H, 0.10f, 0.05f));
                    m.Box(3, new Vector3(s * (H + 0.05f), -0.09f, e * (H + 0.05f)), new Vector3(0.32f, 0.25f, 0.32f));
                    m.Box(3, new Vector3(s * 0.13f, -0.09f, e * (H + 0.09f)), new Vector3(0.26f, 0.25f, 0.17f));
                }
                // Its back: velvet with crowns, a gold crown as big as a piece on each half.
                float a = s < 0 ? -H : 0f, b = s < 0 ? 0f : H, y = -0.235f;
                m.Face(4, new Vector3(a, y, H), new Vector3(a, y, -H), new Vector3(b, y, -H), new Vector3(b, y, H), new Vector2(0.06f, 0f), new Vector2(0.94f, 3f));
                float cx = s * H * 0.5f, k = 1.05f;
                y = -0.262f;
                Vector3 P(float px, float pz) => new Vector3(cx + px * k, y, pz * k);
                void Flat(Vector3 p, Vector3 q, Vector3 r) { if (Vector3.Cross(q - p, r - p).y < 0f) m.Triangle(3, p, q, r); else m.Triangle(3, p, r, q); }
                Flat(P(-0.80f, -0.70f), P(0.80f, -0.70f), P(0.80f, -0.42f));
                Flat(P(-0.80f, -0.70f), P(0.80f, -0.42f), P(-0.80f, -0.42f));
                for (int i = 0; i < 5; i++)
                {
                    float x = (i - 2) * 0.36f, lean = (i - 2) * 0.10f;
                    Flat(P(x - 0.24f, -0.32f), P(x + 0.24f, -0.32f), P(x + lean, 0.62f - 0.05f * Mathf.Abs(i - 2)));
                    float r = 0.10f, top = 0.72f - 0.05f * Mathf.Abs(i - 2);
                    for (int c = 0; c < 6; c++)
                    {
                        float g = c * Mathf.PI / 3f, h = g + Mathf.PI / 3f;
                        Flat(P(x + lean, top), P(x + lean + r * Mathf.Cos(g), top + r * Mathf.Sin(g)), P(x + lean + r * Mathf.Cos(h), top + r * Mathf.Sin(h)));
                    }
                }
                Flat(P(-0.86f, -0.32f), P(0.86f, -0.32f), P(0.80f, -0.10f));
                Flat(P(-0.86f, -0.32f), P(0.80f, -0.10f), P(-0.80f, -0.10f));
                return m.Build("Queen's board");
            }

            /// <summary>Where it lies is drawn first: gold runs out from the blade, both ways round.</summary>
            public void Mark(float u)
            {
                outline.SetActive(u > 0f);
                if (u <= 0f) return;
                u = 1f - Mathf.Pow(1f - Mathf.Clamp01(u), 1.8f);
                const float W = C.Half + 0.16f, T = 0.07f;
                var m = new QcShapes(1);
                foreach (int s in new[] { -1, 1 })
                {
                    var way = new[] { new Vector3(0f, 0f, -W), new Vector3(s * W, 0f, -W), new Vector3(s * W, 0f, W), new Vector3(0f, 0f, W) };
                    float left = u * 4f * W;
                    for (int i = 0; i < 3 && left > 0f; i++)
                    {
                        Vector3 along = way[i + 1] - way[i];
                        float l = Mathf.Min(left, along.magnitude);
                        left -= along.magnitude;
                        Vector3 e = way[i] + along.normalized * l;
                        m.Box(0, (way[i] + e) * 0.5f, new Vector3(Mathf.Abs(e.x - way[i].x) + 2f * T, 0.03f, Mathf.Abs(e.z - way[i].z) + 2f * T));
                    }
                }
                var fresh = m.Build("Queen's outline");
                line.Clear();
                line.SetVertices(fresh.vertices);
                line.SetNormals(fresh.normals);
                line.SetTriangles(fresh.triangles, 0);
                line.RecalculateBounds();
                UnityEngine.Object.Destroy(fresh);
            }

            /// <summary>Its near edge up by <paramref name="tilt"/>, its halves by <paramref name="fold"/>; <paramref name="sunk"/> 0..1: gone back into the floor.</summary>
            public void Place(float tilt, float fold, float sunk = 0f)
            {
                Tilt = tilt;
                Fold = fold;
                Up = sunk < 1f;
                all.gameObject.SetActive(Up);
                pit.SetActive(Up && (tilt > 0.2f || fold > 0.2f) && sunk <= 0f);
                if (!Up) return;
                Quaternion lift = Quaternion.Euler(tilt, 0f, 0f);
                Vector3 far = new Vector3(0f, 0f, C.Half);
                all.SetPositionAndRotation(mid + up * (Rest - 0.32f * sunk) + turn * (far - lift * far), turn * lift);
                float apart = 0.16f * Mathf.Sin(fold * Mathf.Deg2Rad);
                left.localPosition = new Vector3(-apart, 0f, 0f);
                right.localPosition = new Vector3(apart, 0f, 0f);
                left.localRotation = Quaternion.Euler(0f, 0f, -fold);
                right.localRotation = Quaternion.Euler(0f, 0f, fold);
            }

            /// <summary>A place on its near edge as it is now (<paramref name="side"/> -1..1).</summary>
            public Vector3 NearEdge(float side) => all.TransformPoint(new Vector3(side * C.Half, -0.1f, -C.Half));

            public void Destroy()
            {
                if (all != null) UnityEngine.Object.Destroy(all.gameObject);
                if (pit != null) UnityEngine.Object.Destroy(pit);
                if (outline != null) UnityEngine.Object.Destroy(outline);
                foreach (var m in mine) if (m != null) UnityEngine.Object.Destroy(m);
            }
        }

        /// <summary>The board bursts into its 64 squares, out from where the sword went in.</summary>
        void QcShatter(QcBoard board, Vector3 from)
        {
            if (hush || kit == null) return;
            const int N = 64;
            const float Q = C.Half / 4f;
            var cube = new QcShapes(1);
            cube.Box(0, Vector3.zero, Vector3.one);
            var shape = cube.Build("Queen's square");
            var bits = new Transform[N];
            var at = new Vector3[N];
            var v = new Vector3[N];
            var spin = new Vector3[N];
            var under = new GameObject("Queen's squares").transform;
            under.SetParent(root, false);
            for (int i = 0; i < N; i++)
            {
                int x = i % 8, z = i / 8;
                var go = QcObject("Square", under, shape, true, ((x + z) & 1) == 0 ? qcIvory : qcEbony);
                bits[i] = go.transform;
                bits[i].localScale = new Vector3(Q * Random.Range(0.55f, 0.96f), 0.10f, Q * Random.Range(0.55f, 0.96f));
                at[i] = board.Mid + board.Turn * new Vector3((x - 3.5f) * Q, 0.05f, (z - 3.5f) * Q);
                Vector3 off = Flat(at[i] - from);
                float near = 1f - Mathf.Clamp01(off.magnitude / 5f);
                v[i] = (off.sqrMagnitude > 0.01f ? off.normalized : Vector3.forward) * (Random.Range(5f, 9f) * Mathf.Lerp(1f, 1.5f, near)) + Vector3.up * (Random.Range(4f, 9f) * Mathf.Lerp(0.7f, 1.25f, near));
                spin[i] = Random.onUnitSphere * Random.Range(300f, 760f);
            }
            float low = board.Mid.y;
            kit.Run(1.5f, (fx, d) =>
            {
                float t = fx.age;
                for (int i = 0; i < N; i++)
                {
                    if (bits[i] == null) continue;
                    Vector3 p = at[i] + v[i] * t + Vector3.down * (7.4f * t * t);
                    // (Through the floor they fall, and are gone.)
                    bool on = p.y > low - 0.25f;
                    if (bits[i].gameObject.activeSelf != on) bits[i].gameObject.SetActive(on);
                    if (on) bits[i].SetPositionAndRotation(p, board.Turn * Quaternion.Euler(spin[i] * t));
                }
                return true;
            }).end = () =>
            {
                if (under != null) Destroy(under.gameObject);
                if (shape != null) Destroy(shape);
            };
        }

        // ---------------------------------------------------------------- 4: eight carpets, the ways a queen goes

        sealed class QcStar
        {
            const int N = 30, NC = 4, Per = (N + 1) * (NC + 1);
            const float Long = 5.2f, First = 0.5f, Wide = 0.56f;
            readonly PawnRushSkillFx o;
            readonly Vector3 mid;
            readonly float heading;
            readonly float[][,] high = new float[8][,];
            readonly Vector3[] v = new Vector3[8 * Per];
            readonly Mesh mesh;
            readonly GameObject go, disc;
            readonly Mesh discMesh;
            readonly Kit.Prop[] rolls = new Kit.Prop[8];
            readonly QcBoard board;

            public QcStar(PawnRushSkillFx o, Vector3 mid, float heading, QcBoard board)
            {
                this.o = o;
                this.mid = mid;
                this.heading = heading;
                this.board = board;
                mesh = new Mesh { name = "Queen's star", hideFlags = HideFlags.HideAndDontSave };
                mesh.MarkDynamic();
                var uv = new Vector2[v.Length];
                var tri = new List<int>();
                for (int k = 0; k < 8; k++)
                {
                    Vector3 f = Way(k), r = Vector3.Cross(Vector3.up, f);
                    high[k] = QcFloors(N, NC, (i, j) => mid + f * At(i) + r * (Wide * (2f * j / NC - 1f)), mid.y);
                    for (int i = 0; i <= N; i++)
                        for (int j = 0; j <= NC; j++)
                        {
                            Vector3 p = mid + f * At(i) + r * (Wide * (2f * j / NC - 1f));
                            if (board != null) high[k][i, j] = Mathf.Max(high[k][i, j], OnBoard(p));
                            int n = k * Per + i * (NC + 1) + j;
                            uv[n] = new Vector2((float)j / NC, At(i) / (2f * Wide * 2f / 3f));
                            if (i < N && j < NC) tri.AddRange(new[] { n, n + NC + 1, n + 1, n + 1, n + NC + 1, n + NC + 2 });
                        }
                    rolls[k] = o.QbPart(o.meshQbRoll, new Color(0.52f, 0.02f, 0.05f), "Carpet roll", o.RealPolishMaterial(), o.root);
                }
                mesh.vertices = v;
                mesh.uv = uv;
                mesh.triangles = tri.ToArray();
                go = QcObject("Queen's star", o.root, mesh, true, o.qbCarpetMat);
                discMesh = Middle();
                disc = QcObject("Queen's star, middle", o.root, discMesh, false, o.qcGold, o.qcFrame);
                disc.transform.SetPositionAndRotation(new Vector3(mid.x, high[0][0, NC / 2] + 0.03f, mid.z), Quaternion.Euler(0f, heading, 0f));
                Lay(0f, -1f, 0f);
            }

            Vector3 Way(int k) => Quaternion.Euler(0f, heading + k * 45f, 0f) * Vector3.forward;
            static float At(int i) => First + (Long - First) * i / N;

            float OnBoard(Vector3 p)
            {
                Vector3 off = Flat(p - board.Mid), l = Quaternion.Inverse(board.Turn) * off;
                if (Mathf.Abs(l.x) > C.Half + 0.2f || Mathf.Abs(l.z) > C.Half + 0.2f) return float.MinValue;
                return board.Mid.y - (board.Normal.x * off.x + board.Normal.z * off.z) / Mathf.Max(0.3f, board.Normal.y) + 0.05f;
            }

            /// <summary>A gold plate, on it a small star of eight points.</summary>
            static Mesh Middle()
            {
                var m = new QcShapes(2);
                Vector3 D(float deg, float r, float y) => new Vector3(Mathf.Sin(deg * Mathf.Deg2Rad) * r, y, Mathf.Cos(deg * Mathf.Deg2Rad) * r);
                for (int i = 0; i < 32; i++)
                {
                    float a = i * 11.25f, b = a + 11.25f;
                    m.Triangle(0, D(0f, 0f, 0f), D(a, 1.24f, 0f), D(b, 1.24f, 0f));
                    m.Triangle(1, D(0f, 0f, 0.008f), D(a, 1.10f, 0.008f), D(b, 1.10f, 0.008f));
                }
                for (int k = 0; k < 8; k++)
                {
                    Vector3 c = D(0f, 0f, 0.05f), tip = D(k * 45f, 1.0f, 0.016f);
                    m.Triangle(0, c, D(k * 45f - 22.5f, 0.34f, 0.016f), tip);
                    m.Triangle(0, c, tip, D(k * 45f + 22.5f, 0.34f, 0.016f));
                }
                return m.Build("Queen's star, middle");
            }

            /// <summary><paramref name="open"/> 0..1: rolled out; <paramref name="t"/>: seconds since it was struck (below 0: not yet), <paramref name="gone"/> 0..1.</summary>
            public void Lay(float open, float t, float gone)
            {
                open = 1f - Mathf.Pow(1f - Mathf.Clamp01(open), 1.7f);
                float end = Mathf.Lerp(First, Long, open) * (1f - gone);
                for (int k = 0; k < 8; k++)
                {
                    Vector3 f = Way(k), r = Vector3.Cross(Vector3.up, f);
                    for (int i = 0; i <= N; i++)
                    {
                        float x = Mathf.Min(Mathf.Max(end, First * (1f - gone)), At(i)), w = Wide * Mathf.Clamp01((Long - x) / 1.0f + 0.03f) * (1f - gone), up = Wave(x, t);
                        for (int j = 0; j <= NC; j++)
                        {
                            Vector3 p = mid + f * x + r * (w * (2f * j / NC - 1f));
                            p.y = High(k, x, j) + 0.03f + 0.003f * k + up;
                            v[k * Per + i * (NC + 1) + j] = p;
                        }
                    }
                    bool on = t < 0f && open > 0.001f && open < 0.99f;
                    rolls[k].Show(on);
                    if (!on) continue;
                    float rr = Mathf.Lerp(0.24f, 0.07f, open);
                    Vector3 at = mid + f * (end + rr * 0.4f);
                    at.y = High(k, end, NC / 2) + rr + 0.03f;
                    rolls[k].t.SetPositionAndRotation(at, Quaternion.LookRotation(f) * Quaternion.Euler(end / rr * Mathf.Rad2Deg, 0f, 0f) * Quaternion.Euler(0f, 0f, 90f));
                    rolls[k].t.localScale = new Vector3(rr, 2f * Wide * Mathf.Clamp01((Long - end) / 1.0f + 0.2f), rr);
                }
                mesh.vertices = v;
                mesh.RecalculateNormals();
                mesh.RecalculateBounds();
                disc.transform.localScale = Vector3.one * Mathf.Max(0.001f, Mathf.Clamp01(open * 3f) * (1f - gone) * (t > 0f ? 1f + 0.25f * Mathf.Exp(-9f * t) * Mathf.Sin(t * 30f) : 1f));
            }

            /// <summary>Struck, they are shaken out like rugs, a fold running out through each.</summary>
            static float Wave(float x, float t)
            {
                if (t <= 0f) return 0f;
                float c = (x - 0.6f - 10f * t) / 0.62f;
                return 1.25f * Mathf.Exp(-c * c) * Mathf.Clamp01(t / 0.04f) + 0.25f * Mathf.Exp(-5f * t) * Mathf.Abs(Mathf.Sin(x * 3f - t * 24f)) * Mathf.Clamp01(x - 0.8f);
            }

            float High(int k, float x, int j)
            {
                float g = Mathf.Clamp01((x - First) / (Long - First)) * N;
                int i = Mathf.Min((int)g, N - 1);
                return Mathf.Lerp(high[k][i, j], high[k][i + 1, j], g - i);
            }

            public void Destroy()
            {
                if (go != null) UnityEngine.Object.Destroy(go);
                if (disc != null) UnityEngine.Object.Destroy(disc);
                if (mesh != null) UnityEngine.Object.Destroy(mesh);
                if (discMesh != null) UnityEngine.Object.Destroy(discMesh);
                foreach (var r in rolls) if (r != null && r.t != null) UnityEngine.Object.Destroy(r.t.gameObject);
            }
        }
    }
}
