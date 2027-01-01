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
    /// that is rolled out down her lane and stays there as it lies (13:48, "돌진할땐 카펫 접히는거보다 그대로 있는게 나을거같고"), the great chessboard
    /// that lies hidden in the floor, a crown as wide as the board, eight carpets run out as the star of a queen's eight ways, crowns, gold
    /// paper. Each of them is drawn from the movement's own time, so a hit stop holds it too.
    /// </summary>
    public partial class PawnRushSkillFx
    {
        Material qcIvory, qcEbony, qcFrame, qcGold, qcPit, qcVelvet, qcSplash, qcRuby, qcLining, qcShine, qcVeil;
        Texture2D texQcMolten, texQcShine;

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
            qcVelvet = LitMaterials.NewLit(new Color(0.50f, 0.02f, 0.05f), 0.25f, 0f);
            qcRuby = LitMaterials.NewLit(new Color(0.75f, 0.02f, 0.06f), 0.85f, 0f);
            qcRuby.EnableKeyword("_EMISSION");
            qcRuby.SetColor("_EmissionColor", new Color(0.30f, 0.01f, 0.02f));
            // Molten gold: deeper at the foot, pale at the tips.
            texQcMolten = Tex(4, 64, TextureWrapMode.Clamp, (u, v) =>
            {
                Color deep = new Color(0.90f, 0.46f, 0.05f), gold = new Color(1f, 0.67f, 0.16f), pale = new Color(1f, 0.93f, 0.66f);
                Color c = v < 0.55f ? Color.Lerp(deep, gold, Mathf.SmoothStep(0f, 1f, v / 0.55f)) : Color.Lerp(gold, pale, Mathf.SmoothStep(0f, 1f, (v - 0.55f) / 0.45f));
                c.a = 1f;
                return c;
            });
            qcSplash = LitMaterials.NewLit(Color.white, 0.78f, 0.25f);
            qcSplash.EnableKeyword("_EMISSION");
            qcSplash.SetTexture("_BaseMap", texQcMolten);
            qcSplash.SetTexture("_EmissionMap", texQcMolten);
            qcSplash.SetColor("_EmissionColor", new Color(0.62f, 0.55f, 0.45f));
            if (qcSplash.HasProperty("_Cull")) qcSplash.SetFloat("_Cull", 0f);
            qcLining = LitMaterials.NewLit(new Color(1f, 0.67f, 0.18f), 0.55f, 0.25f);
            qcLining.EnableKeyword("_EMISSION");
            qcLining.SetColor("_EmissionColor", new Color(0.24f, 0.13f, 0.02f));
            // Light laid over what is behind it: soft at both its long sides; and as it is.
            texQcShine = Tex(64, 4, TextureWrapMode.Clamp, (u, v) =>
            {
                float x = 1f - Mathf.Abs(2f * u - 1f);
                return new Color(1f, 1f, 1f, 0.65f * x * x + 0.35f * Mathf.Pow(x, 7f));
            });
            qcShine = QcLight("Queen's shine", texQcShine);
            qcVeil = QcLight("Queen's veil", texQbPlain);
            foreach (var m in new[] { qcIvory, qcEbony, qcFrame, qcGold, qcPit, qcVelvet, qcRuby, qcSplash, qcLining }) m.hideFlags = HideFlags.HideAndDontSave;
        }

        static Material QcLight(string name, Texture2D map)
        {
            var m = new Material(Shader.Find(LitMaterials.ParticlesUnlitName)) { hideFlags = HideFlags.HideAndDontSave, name = name };
            LitMaterials.MakeTransparent(m, true);
            m.SetTexture("_BaseMap", map);
            m.SetFloat("_Cull", 0f);
            return m;
        }

        void DestroyQcRoyal()
        {
            foreach (var m in new[] { qcIvory, qcEbony, qcFrame, qcGold, qcPit, qcVelvet, qcRuby, qcSplash, qcLining, qcShine, qcVeil }) if (m != null) Destroy(m);
            foreach (var t in new[] { texQcMolten, texQcShine }) if (t != null) Destroy(t);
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

            /// <summary>A face that looks <paramref name="way"/>, whichever way round its corners are given.</summary>
            public void Side(int m, Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 way)
            {
                if (Vector3.Dot(Vector3.Cross(b - a, c - a) + Vector3.Cross(c - a, d - a), way) < 0f) Face(m, a, d, c, b, Vector2.zero, Vector2.one);
                else Face(m, a, b, c, d, Vector2.zero, Vector2.one);
            }

            /// <summary>A ball, or a cut stone with few sides.</summary>
            public void Ball(int m, Vector3 c, Vector3 size, int round, int high)
            {
                Vector3 On(int i, int j)
                {
                    float a = i * Mathf.PI * 2f / round, b = j * Mathf.PI / high;
                    return new Vector3(Mathf.Sin(b) * Mathf.Sin(a), Mathf.Cos(b), Mathf.Sin(b) * Mathf.Cos(a));
                }
                for (int j = 0; j < high; j++)
                    for (int i = 0; i < round; i++)
                    {
                        Vector3 p = On(i, j), q = On(i + 1, j), r = On(i + 1, j + 1), t = On(i, j + 1);
                        Vector3 way = p + q + r + t;
                        Vector3 A(Vector3 x) => c + Vector3.Scale(x, size);
                        if (j == 0) { if (Vector3.Dot(Vector3.Cross(r - p, t - p), way) > 0f) Triangle(m, A(p), A(r), A(t)); else Triangle(m, A(p), A(t), A(r)); }
                        else if (j == high - 1) { if (Vector3.Dot(Vector3.Cross(q - p, r - p), way) > 0f) Triangle(m, A(p), A(q), A(r)); else Triangle(m, A(p), A(r), A(q)); }
                        else Side(m, A(p), A(q), A(r), A(t), way);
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
            const float Wide = 1.75f, Behind = 0.35f;
            readonly PawnRushSkillFx o;
            readonly Vector3 from, dir, right;
            readonly float len, end;
            readonly float[,] high;
            readonly Vector3[] v = new Vector3[(NA + 1) * (NC + 1)];
            readonly Mesh mesh;
            readonly GameObject go;
            readonly Kit.Prop roll;
            float turned, was, lies = -1f;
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
                Lay(0f, null);
            }

            float High(float l, int j)
            {
                float g = Mathf.Clamp(l / len, 0f, 1f) * NA;
                int i = Mathf.Min((int)g, NA - 1);
                return Mathf.Lerp(high[i, j], high[i + 1, j], g - i);
            }

            /// <summary><paramref name="open"/>: the share of it that is rolled out; it lies as it lies, whoever runs over it.</summary>
            /// <param name="under">A board that lifts under it.</param>
            public void Lay(float open, QcBoard under)
            {
                bool lifts = under != null && under.Up && under.Tilt > 0.05f;
                if (!lifts && Mathf.Abs(open - lies) < 1e-5f) return;
                lies = lifts ? -1f : open;
                Quaternion into = lifts ? Quaternion.Inverse(under.Turn) : Quaternion.identity;
                for (int i = 0; i <= NA; i++)
                {
                    float share = (float)i / NA, l = Mathf.Min(len * share, len * open);
                    for (int j = 0; j <= NC; j++)
                    {
                        Vector3 p = from + dir * l + right * ((2f * j / NC - 1f) * Wide);
                        p.y = High(l, j) + 0.025f + 0.004f * share;
                        if (lifts)
                        {
                            Vector3 b = into * (p - under.Mid);
                            if (Mathf.Abs(b.x) < C.Half + 0.16f && Mathf.Abs(b.z) < C.Half + 0.16f) p += under.Normal * Mathf.Max(0f, (C.Half - b.z) * Mathf.Tan(under.Tilt * Mathf.Deg2Rad) + 0.08f - b.y);
                        }
                        v[i * (NC + 1) + j] = p;
                    }
                }
                mesh.vertices = v;
                mesh.RecalculateNormals();
                mesh.RecalculateBounds();
                bool rolls = open > 0.001f && open < 0.995f;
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

            /// <summary>What of it lies on the board is torn off with it: where all that was. The rest stays.</summary>
            public List<Vector3> Tear(QcBoard board)
            {
                var torn = new List<Vector3>();
                var rest = new List<int>();
                Quaternion into = Quaternion.Inverse(board.Turn);
                for (int i = 0; i < NA; i++)
                    for (int j = 0; j < NC; j++)
                    {
                        int k = i * (NC + 1) + j;
                        Vector3 mid = (v[k] + v[k + NC + 2]) * 0.5f, b = into * (mid - board.Mid);
                        if (Mathf.Abs(b.x) < C.Half + 0.2f && Mathf.Abs(b.z) < C.Half + 0.2f && Mathf.Abs(b.y) < 1.4f) torn.Add(mid);
                        else rest.AddRange(new[] { k, k + NC + 1, k + 1, k + 1, k + NC + 1, k + NC + 2 });
                    }
                mesh.triangles = rest.ToArray();
                return torn;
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

        // ---------------------------------------------------------------- 5: eight carpets, the ways a queen goes

        sealed class QcStar
        {
            const int N = 34, NC = 4, Per = (N + 1) * (NC + 1);
            const float First = 0.5f, Wide = 0.62f;
            /// <summary>As far as the blow reaches: whoever is beyond their ends is out of it.</summary>
            static readonly float Long = C.MateRound;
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

            /// <summary>How far the carpet of that way is rolled out so long after the first beat's count began.</summary>
            static float Opened(int k, float since) => 1f - Mathf.Pow(1f - Mathf.Clamp01((since - C.Beats[Beat[k]]) / C.BeatRun), 1.8f);
            /// <summary>On which beat each way comes: before her and behind her, to her sides, then the slanting ones, across from one another.</summary>
            static readonly int[] Beat = { 0, 4, 2, 6, 1, 5, 3, 7 };
            /// <summary>The way that comes on that beat.</summary>
            public static int WayOf(int beat) => Array.IndexOf(Beat, beat);
            public static int BeatOf(int way) => Beat[way];

            /// <summary>A place on the carpet of that way, so far from the middle.</summary>
            public Vector3 On(int k, float x, float side = 0f)
            {
                Vector3 f = Way(k), p = mid + f * x + Vector3.Cross(Vector3.up, f) * side;
                p.y = High(k, Mathf.Clamp(x, First, Long), NC / 2) + 0.05f;
                return p;
            }

            /// <summary><paramref name="since"/>: how long its wind-up has run (a carpet with each beat); <paramref name="t"/>: seconds since it was struck
            /// (below 0: not yet), <paramref name="gone"/> 0..1.</summary>
            public void Lay(float since, float t, float gone)
            {
                for (int k = 0; k < 8; k++)
                {
                    float open = Opened(k, since), end = Mathf.Lerp(First, Long, open) * (1f - gone);
                    Vector3 f = Way(k), r = Vector3.Cross(Vector3.up, f);
                    for (int i = 0; i <= N; i++)
                    {
                        float x = Mathf.Min(Mathf.Max(end, First * (1f - gone)), At(i)), w = open <= 0f ? 0f : Wide * Mathf.Clamp01((Long - x) / 1.0f + 0.03f) * (1f - gone), up = Wave(x, t);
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
                // (The plate in the middle grows with each beat.)
                float plate = 0.35f;
                for (int i = 0; i < 8; i++) plate += 0.65f / 8f * Kit.EaseOutBack(Mathf.Clamp01((since - C.Beats[i]) / 0.12f));
                disc.transform.localScale = Vector3.one * Mathf.Max(0.001f, (since < C.Beats[0] ? 0f : plate) * (1f - gone) * (t > 0f ? 1f + 0.25f * Mathf.Exp(-9f * t) * Mathf.Sin(t * 30f) : 1f));
            }

            /// <summary>Struck, they are shaken out like rugs, a fold running out through each.</summary>
            static float Wave(float x, float t)
            {
                if (t <= 0f) return 0f;
                float c = (x - 0.6f - 15f * t) / 0.7f;
                return Mathf.Lerp(1.25f, 0.55f, Mathf.Clamp01((x - 2f) / 1.5f)) * Mathf.Exp(-c * c) * Mathf.Clamp01(t / 0.04f) + 0.16f * Mathf.Exp(-9f * t) * Mathf.Abs(Mathf.Sin(x * 3f - t * 24f)) * Mathf.Clamp01(x - 0.8f);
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

        // ---------------------------------------------------------------- 4: a crown as wide as the board

        /// <summary>Eight leaves, each a piece of the ring and a point, that hang on the floor by their feet: the sword draws it in the sky leaf by leaf,
        /// it comes down round them, rocks like a dropped coin; struck, it opens like a flower, a point on every carpet.</summary>
        sealed class QcCrown
        {
            const float R = C.CrownRound, Foot = 0.14f, Band = 0.50f, Rim = 0.62f, Low = C.CrownLow, Top = 2.02f;
            readonly PawnRushSkillFx o;
            readonly Transform all;
            readonly Transform[] leaf = new Transform[8];
            readonly GameObject mark;
            readonly Mesh one, ring;
            readonly Vector3 mid, up;
            readonly Quaternion turn;
            public Vector3 Mid => mid;
            /// <summary>How high its foot is over the floor now.</summary>
            public float High { get; private set; }

            public QcCrown(PawnRushSkillFx o, Vector3 mid, Vector3 dir, Vector3 up)
            {
                this.o = o;
                this.mid = mid;
                this.up = up;
                turn = C.BoardTurn(dir, up);
                all = new GameObject("Queen's crown").transform;
                all.SetParent(o.root, false);
                one = Leaf();
                for (int k = 0; k < 8; k++)
                {
                    leaf[k] = QcObject("Leaf", all, one, true, o.qcGold, o.qcVelvet, o.qcIvory, o.qcRuby).transform;
                    leaf[k].gameObject.SetActive(false);
                }
                ring = Ring();
                mark = QcObject("Queen's crown, its place", o.root, ring, false, o.qcGold);
                mark.SetActive(false);
            }

            public Quaternion Way(int k) => turn * Quaternion.Euler(0f, k * 45f, 0f);

            /// <summary>Its foot in the middle at 0, z outwards.</summary>
            static Mesh Leaf()
            {
                const int N = 14, M = 5;
                var g = new QcShapes(4);
                Vector3 P(float deg, float r, float y)
                {
                    float a = deg * Mathf.Deg2Rad;
                    return new Vector3(Mathf.Sin(a) * r, y, Mathf.Cos(a) * r - R);
                }
                float Lean(float y) => 0.20f * Mathf.Pow(Mathf.Max(0f, y - Rim) / 1.4f, 2f);
                // A point's outline: hollow from foot to tip, a little belly under it.
                float Edge(float deg)
                {
                    float x = 1f - Mathf.Abs(deg) / 22.5f;
                    return Low + (Top - Low) * (0.80f * Mathf.Pow(x, 1.9f) + 0.20f * Mathf.SmoothStep(0f, 1f, (x - 0.55f) / 0.45f));
                }
                for (int i = 0; i < N; i++)
                {
                    float a = -22.5f + 45f * i / N, b = a + 45f / N, m = (a + b) * 0.5f;
                    Vector3 outer = Quaternion.Euler(0f, m, 0f) * Vector3.forward, inner = -outer;
                    void Ringed(int mat, float y0, float y1, float ro, float ri)
                    {
                        g.Side(mat, P(a, ro, y0), P(a, ro, y1), P(b, ro, y1), P(b, ro, y0), outer);
                        g.Side(mat, P(a, ri, y0), P(a, ri, y1), P(b, ri, y1), P(b, ri, y0), inner);
                        g.Side(mat, P(a, ri, y1), P(a, ro, y1), P(b, ro, y1), P(b, ri, y1), Vector3.up);
                        g.Side(mat, P(a, ri, y0), P(a, ro, y0), P(b, ro, y0), P(b, ri, y0), Vector3.down);
                    }
                    Ringed(0, 0f, Foot, R + 0.11f, R - 0.11f);
                    Ringed(1, Foot, Band, R + 0.05f, R - 0.05f);
                    Ringed(0, Band, Rim, R + 0.11f, R - 0.11f);
                    float ha = Edge(a), hb = Edge(b);
                    for (int j = 0; j < M; j++)
                    {
                        float ya = Mathf.Lerp(Rim, ha, (float)j / M), yb = Mathf.Lerp(Rim, hb, (float)j / M), za = Mathf.Lerp(Rim, ha, (j + 1f) / M), zb = Mathf.Lerp(Rim, hb, (j + 1f) / M);
                        g.Side(0, P(a, R + 0.05f + Lean(ya), ya), P(a, R + 0.05f + Lean(za), za), P(b, R + 0.05f + Lean(zb), zb), P(b, R + 0.05f + Lean(yb), yb), outer);
                        // (Lined with velvet, but for a gold hem.)
                        g.Side(j == M - 1 ? 0 : 1, P(a, R - 0.05f + Lean(ya), ya), P(a, R - 0.05f + Lean(za), za), P(b, R - 0.05f + Lean(zb), zb), P(b, R - 0.05f + Lean(yb), yb), inner);
                    }
                    g.Side(0, P(a, R - 0.05f + Lean(ha), ha), P(a, R + 0.05f + Lean(ha), ha), P(b, R + 0.05f + Lean(hb), hb), P(b, R - 0.05f + Lean(hb), hb), Vector3.up);
                }
                g.Ball(2, P(0f, R + 0.02f + Lean(Top), Top + 0.10f), Vector3.one * 0.17f, 12, 7);
                g.Ball(3, P(0f, R + 0.09f, 0.32f), new Vector3(0.19f, 0.145f, 0.09f), 8, 4);
                g.Ball(3, P(0f, R + 0.09f + Lean(1.05f), 1.02f), new Vector3(0.12f, 0.17f, 0.07f), 6, 4);
                foreach (float a in new[] { -16.5f, -9f, 9f, 16.5f }) g.Ball(2, P(a, R + 0.07f, 0.32f), Vector3.one * 0.075f, 8, 5);
                return g.Build("Queen's crown, a leaf");
            }

            /// <summary>Where it is going to stand: a gold ring, eight ticks inwards.</summary>
            static Mesh Ring()
            {
                const int N = 64;
                var g = new QcShapes(1);
                Vector3 D(float deg, float r) => new Vector3(Mathf.Sin(deg * Mathf.Deg2Rad) * r, 0f, Mathf.Cos(deg * Mathf.Deg2Rad) * r);
                for (int i = 0; i < N; i++)
                {
                    float a = i * 360f / N, b = a + 360f / N;
                    g.Side(0, D(a, R - 0.06f), D(a, R + 0.06f), D(b, R + 0.06f), D(b, R - 0.06f), Vector3.up);
                }
                for (int k = 0; k < 8; k++)
                {
                    float a = k * 45f;
                    g.Side(0, D(a - 2.4f, R - 0.05f), D(a - 0.3f, R - 0.62f), D(a + 0.3f, R - 0.62f), D(a + 2.4f, R - 0.05f), Vector3.up);
                }
                return g.Build("Queen's crown, its place");
            }

            /// <param name="drawn">0..1: leaf after leaf it is there.</param>
            /// <param name="high">Its foot over the floor.</param>
            /// <param name="lean">...leaning so far (degrees), which way.</param>
            /// <param name="open">Its points fallen outwards (degrees); <paramref name="kick"/>: that much more for each of them.</param>
            /// <param name="gone">0..1: it sinks away, or up there shrinks to nothing.</param>
            public void Place(float drawn, float high, float lean, float way, float open, float[] kick, float gone)
            {
                High = high;
                bool there = drawn > 0f && gone < 1f;
                all.gameObject.SetActive(there);
                if (!there) { mark.SetActive(false); return; }
                bool aloft = high > 0.4f;
                Vector3 axis = Quaternion.Euler(0f, way, 0f) * Vector3.right;
                all.SetPositionAndRotation(mid + up * (high + 0.05f + 0.11f * Mathf.Clamp01(open / 60f) + R * Mathf.Sin(lean * Mathf.Deg2Rad) - (aloft ? 0f : gone * Mathf.Lerp(2.6f, 0.5f, open / 90f))), turn * Quaternion.AngleAxis(lean, axis));
                all.localScale = Vector3.one * (aloft ? 1f - gone : 1f);
                for (int k = 0; k < 8; k++)
                {
                    float u = Mathf.Clamp01((drawn * 1.36f - k * 0.125f) / 0.36f);
                    if (leaf[k].gameObject.activeSelf != u > 0f) leaf[k].gameObject.SetActive(u > 0f);
                    if (u <= 0f) continue;
                    Quaternion q = Quaternion.Euler(0f, k * 45f, 0f);
                    leaf[k].localPosition = q * Vector3.forward * R;
                    leaf[k].localRotation = q * Quaternion.Euler(open + (kick != null ? kick[k] : 0f), 0f, 0f);
                    leaf[k].localScale = new Vector3(Mathf.Clamp01(u * 2f), Mathf.Max(0.02f, Kit.EaseOutBack(u)), 1f);
                }
            }

            /// <summary>Struck: as it opens its lining is gold, eight leaves of it on the red.</summary>
            public void Gild()
            {
                foreach (var l in leaf) l.GetComponent<MeshRenderer>().sharedMaterials = new[] { o.qcGold, o.qcLining, o.qcIvory, o.qcRuby };
            }

            /// <summary>The ring on the floor under it, drawn together from wider as it comes; its shadow.</summary>
            public void Mark(float u, float dark)
            {
                bool on = u > 0f;
                if (mark.activeSelf != on) mark.SetActive(on);
                if (!on) return;
                mark.transform.SetPositionAndRotation(mid + up * 0.085f, turn);
                mark.transform.localScale = new Vector3(1f, 1f, 1f) * Mathf.Lerp(1.55f, 1f, Kit.EaseOut(Mathf.Clamp01(u)));
                if (dark > 0.01f) o.DrawShade(mid + up * 0.075f, R * 1.12f, dark);
            }

            /// <summary>The tip of that point as it stands or lies now.</summary>
            public Vector3 Tip(int k) => leaf[k].TransformPoint(new Vector3(0f, Top, 0.2f));

            public void Destroy()
            {
                if (all != null) UnityEngine.Object.Destroy(all.gameObject);
                if (mark != null) UnityEngine.Object.Destroy(mark);
                if (one != null) UnityEngine.Object.Destroy(one);
                if (ring != null) UnityEngine.Object.Destroy(ring);
            }
        }

        // ---------------------------------------------------------------- 5: what is thrown up

        /// <summary>A drop that falls into milk throws up a crown: so does she, one within another. A sheet of gold bursts up all round the sword, higher
        /// than a house at its eight points, which bend outwards and fly off as crowns; round it, between its points, a lower and wider one runs
        /// out over the carpets; they fall to pieces, and there she stands.</summary>
        void QcCrownBurst(QcShow a, Vector3 at, Quaternion turn)
        {
            QcSplash(a, at, turn, 0f, 6.0f, 0.8f, 2.5f, 2.1f, 1.05f, 0.38f, true);
            QcSplash(a, at, turn * Quaternion.Euler(0f, 22.5f, 0f), 0.07f, 2.5f, 1.6f, 5.0f, 1.0f, 0.72f, 0.20f, false);
        }

        /// <param name="tall">How high its points go; <paramref name="from"/>, <paramref name="to"/>: its foot's radius; <paramref name="flares"/>: so much wider at the top.</param>
        /// <param name="off">From then on it falls.</param>
        void QcSplash(QcShow a, Vector3 at, Quaternion turn, float delay, float tall, float from, float to, float flares, float life, float off, bool crowns)
        {
            if (hush || kit == null) return;
            const int NA = 128, NR = 11;
            var mesh = new Mesh { name = "Queen's splash", hideFlags = HideFlags.HideAndDontSave };
            mesh.MarkDynamic();
            var v = new Vector3[(NA + 1) * (NR + 1)];
            var uv = new Vector2[v.Length];
            var tri = new List<int>();
            for (int i = 0; i < NA; i++)
                for (int j = 0; j < NR; j++)
                {
                    int k = i * (NR + 1) + j;
                    tri.AddRange(new[] { k, k + 1, k + NR + 2, k, k + NR + 2, k + NR + 1 });
                }
            mesh.vertices = v;
            mesh.triangles = tri.ToArray();
            var go = QcObject("Queen's splash", root, mesh, true, qcSplash);
            go.transform.SetPositionAndRotation(at, turn);
            bool flown = !crowns;
            kit.Run(delay + life, (fx, d) =>
            {
                float t = fx.age - delay;
                go.SetActive(t > 0f);
                if (t <= 0f) return true;
                float rise = 1f - Mathf.Pow(1f - Mathf.Clamp01(t / 0.26f), 3f), fall = Mathf.Clamp01((t - off) / (life - off));
                float top = tall * rise * (1f - fall * fall), foot = Mathf.Lerp(from, to, 1f - Mathf.Pow(1f - Mathf.Clamp01(t / 0.5f), 2f)) + 0.7f * fall, flare = Mathf.Lerp(0.3f, flares, rise) + 1.1f * fall;
                float low = Mathf.Lerp(0.40f, 0.02f, fall), sharp = Mathf.Lerp(1.1f, 4f, fall);
                for (int i = 0; i <= NA; i++)
                {
                    float g = i * 2f * Mathf.PI / NA, p = Mathf.Pow(0.5f + 0.5f * Mathf.Cos(8f * g), sharp), h = low + (1f - low) * p;
                    for (int j = 0; j <= NR; j++)
                    {
                        float u = (float)j / NR, y = top * h * u, w = y / tall;
                        float r = foot + flare * w * w + 0.12f * Mathf.Sin(g * 24f + t * 26f + u * 5f) * (1f - u) * rise + 0.05f * Mathf.Cos(g * 40f) * u * rise;
                        // (Its points draw together towards their tips.)
                        float turned = g - Mathf.Sin(8f * g) / 8f * 0.75f * u * p;
                        v[i * (NR + 1) + j] = new Vector3(Mathf.Sin(turned) * r, y - 0.05f, Mathf.Cos(turned) * r);
                        uv[i * (NR + 1) + j] = new Vector2(0.5f, Mathf.Clamp01(w * 0.92f + 0.10f * u));
                    }
                }
                mesh.vertices = v;
                mesh.uv = uv;
                mesh.RecalculateNormals();
                mesh.RecalculateBounds();
                if (!flown && t > off * 0.75f)
                {
                    flown = true;
                    for (int k = 0; k < 8; k++)
                    {
                        Vector3 way = turn * Quaternion.Euler(0f, k * 45f, 0f) * Vector3.forward, tip = at + way * (foot + flare) + Vector3.up * top;
                        QbCrownToss(tip, way * Random.Range(2.2f, 4.2f) + Vector3.up * Random.Range(1.5f, 4f), 0f, Random.Range(1.5f, 2.1f), at.y);
                        for (int c = 0; c < 9; c++) QcPaper(a, tip, way * Random.Range(0.5f, 5f) + Random.insideUnitSphere * 2.5f + Vector3.up * Random.Range(0f, 4f), Random.Range(1.6f, 2.8f), at.y, 1.2f);
                    }
                }
                return true;
            }).end = () =>
            {
                if (go != null) Destroy(go);
                if (mesh != null) Destroy(mesh);
            };
        }
    }
}
