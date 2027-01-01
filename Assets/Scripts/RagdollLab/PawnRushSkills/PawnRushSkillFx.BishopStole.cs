using System.Collections.Generic;
using ChessFight.Game;
using ChessFight.Network;
using UnityEngine;
using UnityEngine.Rendering;
using Kit = ChessFight.RagdollLab.SkillInkKit;

namespace ChessFight.RagdollLab
{
    /// <summary>
    /// The bishop's stole (R1250, the user 2027-01-01: "이걸로 갈게. 그리고 밧줄에서 영대로 컨셉이 바뀌면 물리도 좀 더 팽팽하거나 탄성이 있는 긴
    /// 천 느낌으로 가도 될거같아"): the long band of cloth a bishop wears round the neck, both ends hanging down in front. It is one and
    /// the same cloth all the way: worn, whipped off over the head, swung round, thrown, wound round the enemy's body (never the
    /// neck), stretched as he is dragged, and back round the neck. PROTOTYPE, a look to choose by: on while
    /// <see cref="PawnRushSkillParams.ropeStole"/>; off, the rope (PawnRushSkillFx.BishopCord.cs) is drawn as before. Hooked on the
    /// course or tied: PawnRushSkillFx.BishopStole.Tied.cs.
    /// </summary>
    public partial class PawnRushSkillFx
    {
        const float StoleWide = 0.088f, StoleEndWide = 0.125f, StoleFringe = 0.05f, StoleTile = 0.13f, StoleEndSeg = 0.052f;
        // Its rows, from the near end: the near end that hangs, what is between the hands, what runs out, the far end that hangs.
        const int StoleNear = 7, StoleHand = StoleNear + 12, StoleOut = StoleHand + 26, StoleRows = StoleOut + 8;
        const int StolePanel = 4;   // how many of the last links are the broad end with the cross on it

        bool StoleOn => Params != null && Params.bishopRope && Params.ropeStole && RagdollPawn.CordOn;

        /// <summary>The rope of a stole that goes from the hands to a piece: drawn as the cloth, not as a rope.</summary>
        bool StoleDraws(SkillRope r) => StoleOn && r != null && !r.Tied && r.A.kind == RopeEndKind.Hands && r.B.kind == RopeEndKind.Piece;

        // ---------------------------------------------------------------- how round the pieces are

        // Their bodies' radius every 5 cm from 0.10 m up, measured off the skins (arms and legs left out).
        static readonly float[] RoundBishop = { .218f, .2f, .166f, .15f, .128f, .11f, .097f, .088f, .1f, .13f },
            RoundPawn = { .25f, .283f, .28f, .235f, .204f, .172f, .155f, .145f, .133f, .15f },
            RoundRook = { .321f, .31f, .299f, .267f, .24f, .232f, .226f, .222f, .22f, .22f },
            RoundKnight = { .29f, .275f, .261f, .22f, .208f, .18f, .187f, .22f, .26f, .28f },
            RoundQueen = { .259f, .243f, .225f, .192f, .16f, .142f, .125f, .1f, .092f, .092f };

        static float RoundAt(PieceKind kind, float y)
        {
            var t = kind == PieceKind.Bishop ? RoundBishop : kind == PieceKind.Rook ? RoundRook : kind == PieceKind.Knight ? RoundKnight
                : kind == PieceKind.Queen || kind == PieceKind.King ? RoundQueen : RoundPawn;
            float f = Mathf.Clamp((y - 0.1f) / 0.05f, 0f, t.Length - 1.001f);
            int i = (int)f;
            return Mathf.Lerp(t[i], t[i + 1], f - i);
        }

        // ---------------------------------------------------------------- the cloth

        /// <summary>A long narrow cloth: rows of two points (its two edges) joined along, across and corner to corner (Verlet), so it hangs,
        /// folds, twists and flutters as a band and not as a string. A row may be held at a place, or drawn toward one.</summary>
        sealed class StoleCloth
        {
            public readonly int n;
            public readonly Vector3[] a, b;
            readonly Vector3[] pa, pb, ga, gb;
            /// <summary>How long it is from each row to the next, how wide each row is, and how hard a row goes to its place (0 free, 1 held).</summary>
            public readonly float[] seg, wide, soft;
            /// <summary>The link after this row is off (the turns round the enemy lie between, drawn by themselves).</summary>
            public int cut = -1;
            public float air = 0.985f, fall = 1f;

            public StoleCloth(int rows)
            {
                n = rows;
                a = new Vector3[n]; b = new Vector3[n]; pa = new Vector3[n]; pb = new Vector3[n]; ga = new Vector3[n]; gb = new Vector3[n];
                seg = new float[n]; wide = new float[n]; soft = new float[n];
            }

            public Vector3 Mid(int i) => (a[i] + b[i]) * 0.5f;

            public void Free()
            {
                for (int i = 0; i < n; i++) soft[i] = 0f;
            }

            /// <summary>Row <paramref name="i"/> to a place: its middle, the way from its second edge to its first, how hard.</summary>
            public void Goal(int i, Vector3 at, Vector3 across, float hard, float narrow = 1f)
            {
                Vector3 half = across * (wide[i] * 0.5f * narrow);
                ga[i] = at + half;
                gb[i] = at - half;
                soft[i] = hard;
            }

            /// <summary>All of it at rest where its goals are.</summary>
            public void Snap()
            {
                for (int i = 0; i < n; i++)
                {
                    a[i] = pa[i] = ga[i];
                    b[i] = pb[i] = gb[i];
                }
            }

            public void Step(float dt, System.Func<Vector3, Vector3> keepOut)
            {
                if (dt <= 0f) return;
                int parts = Mathf.Clamp(Mathf.CeilToInt(dt * 120f), 1, 4);
                float h = Mathf.Min(dt, 1f / 20f) / parts;
                Vector3 g = Vector3.down * (9.81f * fall * h * h);
                for (int k = 0; k < parts; k++)
                {
                    for (int i = 0; i < n; i++)
                    {
                        Vector3 va = (a[i] - pa[i]) * air, vb = (b[i] - pb[i]) * air;
                        pa[i] = a[i];
                        pb[i] = b[i];
                        a[i] += va + g;
                        b[i] += vb + g;
                        if (soft[i] <= 0f) continue;
                        float t = soft[i] >= 1f ? 1f : 1f - Mathf.Pow(1f - soft[i], h * 60f);
                        a[i] = Vector3.Lerp(a[i], ga[i], t);
                        b[i] = Vector3.Lerp(b[i], gb[i], t);
                    }
                    for (int it = 0; it < 12; it++)
                    {
                        for (int i = 0; i < n; i++)
                        {
                            float mi = soft[i] >= 1f ? 0f : 1f;
                            if (mi > 0f) Join(ref a[i], ref b[i], Vector3.Distance(ga[i], gb[i]) > 0.001f && soft[i] > 0f ? Vector3.Distance(ga[i], gb[i]) : wide[i], 1f, 1f, 0.8f);
                            if (i + 1 >= n || i == cut) continue;
                            float mj = soft[i + 1] >= 1f ? 0f : 1f;
                            if (mi + mj <= 0f) continue;
                            Join(ref a[i], ref a[i + 1], seg[i], mi, mj, 1f);
                            Join(ref b[i], ref b[i + 1], seg[i], mi, mj, 1f);
                            float w = (wide[i] + wide[i + 1]) * 0.5f, diag = Mathf.Sqrt(seg[i] * seg[i] + w * w);
                            Join(ref a[i], ref b[i + 1], diag, mi, mj, 0.35f);
                            Join(ref b[i], ref a[i + 1], diag, mi, mj, 0.35f);
                            // It does not fold up on itself.
                            if (i + 2 >= n || i + 1 == cut) continue;
                            float mk = soft[i + 2] >= 1f ? 0f : 1f, two = (seg[i] + seg[i + 1]) * 0.8f;
                            if (mi + mk <= 0f) continue;
                            if ((a[i] - a[i + 2]).sqrMagnitude < two * two) Join(ref a[i], ref a[i + 2], two, mi, mk, 0.25f);
                            if ((b[i] - b[i + 2]).sqrMagnitude < two * two) Join(ref b[i], ref b[i + 2], two, mi, mk, 0.25f);
                        }
                    }
                    if (keepOut != null)
                        for (int i = 0; i < n; i++)
                        {
                            if (soft[i] >= 1f) continue;
                            a[i] = keepOut(a[i]);
                            b[i] = keepOut(b[i]);
                        }
                }
            }

            static void Join(ref Vector3 p, ref Vector3 q, float len, float mp, float mq, float hard)
            {
                Vector3 d = q - p;
                float m = d.magnitude;
                if (m < 1e-6f || mp + mq <= 0f) return;
                d *= (m - len) / m * hard / (mp + mq);
                p += d * mp;
                q -= d * mq;
            }
        }

        // ---------------------------------------------------------------- its picture

        Material stoleBand, stoleEnd;
        Texture2D stoleBandTex, stoleEndTex;

        static readonly Color StolePurple = new Color32(134, 52, 196, 255), StoleDeep = new Color32(112, 38, 172, 255),
            StoleGold = new Color32(232, 184, 74, 255), StoleGoldDark = new Color32(176, 124, 36, 255), StoleLining = new Color32(158, 88, 214, 255);

        /// <summary>The band (one length of the pattern, its face on the left half, the lining on the right) and the broad end with its cross.</summary>
        void StoleMaterials()
        {
            if (stoleBand != null) return;
            const int H = 64;   // px across one side of the band
            int bh = 96, eh = 224;
            var px = new Color[H * 2 * bh];
            for (int y = 0; y < bh; y++)
                for (int x = 0; x < H * 2; x++)
                {
                    bool back = x >= H;
                    float u = (x % H + 0.5f) / H, v = (y + 0.5f) / bh, side = Mathf.Min(u, 1f - u);
                    Color c = back ? StoleLining : Color.Lerp(StolePurple, StoleDeep, 0.5f + 0.5f * Mathf.Sin((u * 9f + v * 6f) * Mathf.PI * 2f) * 0.4f);
                    if (side < 0.025f) c = StoleGoldDark;
                    else if (side < 0.13f) c = StoleGold;
                    else if (side < 0.155f) c = StoleDeep;
                    // A gold lozenge in the middle of each length: how far apart they are shows how far it is stretched.
                    float loz = Mathf.Abs(u - 0.5f) * 1.9f + Mathf.Abs(v - 0.5f) * 1.7f;
                    if (loz < 0.34f) c = loz < 0.17f ? StoleDeep : StoleGold;
                    px[y * H * 2 + x] = c;
                }
            stoleBandTex = Tex(px, H * 2, bh, TextureWrapMode.Repeat, "Bishop stole band");
            px = new Color[H * 2 * eh];
            for (int y = 0; y < eh; y++)
                for (int x = 0; x < H * 2; x++)
                {
                    bool back = x >= H;
                    float u = (x % H + 0.5f) / H, v = (y + 0.5f) / eh, side = Mathf.Min(u, 1f - u);
                    Color c = back ? StoleLining : Color.Lerp(StolePurple, StoleDeep, 0.5f + 0.5f * Mathf.Sin((u * 9f + v * 14f) * Mathf.PI * 2f) * 0.4f);
                    if (side < 0.025f) c = StoleGoldDark;
                    else if (side < 0.11f) c = StoleGold;
                    if (v > 0.88f) c = v > 0.905f ? StoleGold : StoleGoldDark;
                    // Its cross, arms widening outward.
                    float cx = Mathf.Abs(u - 0.5f) * 0.125f, cy = Mathf.Abs(v - 0.5f) * 0.208f, far = Mathf.Max(cx, cy), near = Mathf.Min(cx, cy);
                    if (far < 0.036f && near < 0.006f + far * 0.32f) c = StoleGold;
                    else if (far < 0.0385f && near < 0.0085f + far * 0.32f) c = StoleGoldDark;
                    px[y * H * 2 + x] = c;
                }
            stoleEndTex = Tex(px, H * 2, eh, TextureWrapMode.Clamp, "Bishop stole end");
            stoleBand = Mat(stoleBandTex, "Bishop stole band");
            stoleEnd = Mat(stoleEndTex, "Bishop stole end");

            static Texture2D Tex(Color[] c, int w, int h, TextureWrapMode wrap, string name)
            {
                var t = new Texture2D(w, h, TextureFormat.RGBA32, true) { name = name, wrapMode = wrap, filterMode = FilterMode.Trilinear, anisoLevel = 4, hideFlags = HideFlags.HideAndDontSave };
                t.SetPixels(c);
                t.Apply(true);
                return t;
            }

            static Material Mat(Texture2D t, string name)
            {
                var m = LitMaterials.NewLit(Color.white, 0.3f);
                m.mainTexture = t;
                m.name = name;
                m.hideFlags = HideFlags.HideAndDontSave;
                return m;
            }
        }

        void DestroyStole()
        {
            if (stoleBand != null) Destroy(stoleBand);
            if (stoleEnd != null) Destroy(stoleEnd);
            if (stoleBandTex != null) Destroy(stoleBandTex);
            if (stoleEndTex != null) Destroy(stoleEndTex);
            stoleBand = stoleEnd = null;
            stoleBandTex = stoleEndTex = null;
        }

        /// <summary>One row to draw: its two edges, and how far along the pattern it lies.</summary>
        struct StoleRow
        {
            public Vector3 a, b;
            public float s;
        }

        /// <summary>The cloth as a mesh: a face and a lining a hair apart, its broad ends, their fringes.</summary>
        sealed class StoleMesh
        {
            public readonly Mesh mesh = new Mesh { name = "Bishop stole", hideFlags = HideFlags.HideAndDontSave };
            readonly List<Vector3> v = new List<Vector3>(), nrm = new List<Vector3>();
            readonly List<Vector2> uv = new List<Vector2>();
            readonly List<int> band = new List<int>(), end = new List<int>();

            public StoleMesh() => mesh.MarkDynamic();

            public void Begin()
            {
                v.Clear();
                nrm.Clear();
                uv.Clear();
                band.Clear();
                end.Clear();
            }

            /// <summary>Rows from <paramref name="from"/> to <paramref name="to"/>. <paramref name="part"/>: 0 the band, 1 a broad end whose
            /// outer end is the last row, -1 one whose outer end is the first.</summary>
            public void Strip(List<StoleRow> r, int from, int to, int part)
            {
                int count = to - from;
                if (count < 1) return;
                for (int side = 0; side < 2; side++)
                {
                    int first = v.Count;
                    for (int i = from; i <= to; i++)
                    {
                        Vector3 along = (r[Mathf.Min(i + 1, r.Count - 1)].a + r[Mathf.Min(i + 1, r.Count - 1)].b) - (r[Mathf.Max(i - 1, 0)].a + r[Mathf.Max(i - 1, 0)].b);
                        Vector3 across = r[i].a - r[i].b, up = Vector3.Cross(along, across).normalized;
                        if (up.sqrMagnitude < 0.5f) up = v.Count > first ? nrm[nrm.Count - 1] * (side == 0 ? 1f : -1f) : Vector3.up;
                        Vector3 face = side == 0 ? up : -up;
                        float w = part == 0 ? r[i].s / StoleTile : part > 0 ? (i - from) / (float)count : (to - i) / (float)count;
                        // (three points across, the middle a little out: a cloth is never quite flat)
                        for (int k = 0; k < 3; k++)
                        {
                            float u = k * 0.5f;
                            v.Add(Vector3.Lerp(r[i].a, r[i].b, u) + up * (k == 1 ? 0.005f : 0f) + face * 0.0018f);
                            nrm.Add((face + across.normalized * ((0.5f - u) * (side == 0 ? 0.5f : -0.5f))).normalized);
                            uv.Add(new Vector2(side == 0 ? u * 0.5f : 0.5f + u * 0.5f, w));
                        }
                    }
                    var tri = part == 0 ? band : end;
                    for (int i = 0; i < count; i++)
                        for (int k = 0; k < 2; k++)
                        {
                            int p = first + i * 3 + k, q = p + 3;
                            if (side == 1) { tri.Add(p); tri.Add(q); tri.Add(p + 1); tri.Add(p + 1); tri.Add(q); tri.Add(q + 1); }
                            else { tri.Add(p); tri.Add(p + 1); tri.Add(q); tri.Add(p + 1); tri.Add(q + 1); tri.Add(q); }
                        }
                }
            }

            /// <summary>The cloth drawn together: from a flat band (<paramref name="round"/> 0) to a cord wrung tight (1). Its face on one half of it and its
            /// lining on the other (a flat band shows its face on both), so that wrung, the gold of its edges runs round it.</summary>
            public void Wrung(List<StoleRow> r, float round, bool bothFaces)
            {
                const int Half = 4;
                int first = v.Count, per = 2 * (Half + 1);
                if (r.Count < 2) return;
                for (int i = 0; i < r.Count; i++)
                {
                    int n = Mathf.Min(i + 1, r.Count - 1), m = Mathf.Max(i - 1, 0);
                    Vector3 along = (r[n].a + r[n].b) - (r[m].a + r[m].b), across = r[i].a - r[i].b, mid = (r[i].a + r[i].b) * 0.5f;
                    float wide = Mathf.Max(0.002f, across.magnitude * 0.5f), thick = Mathf.Lerp(0.002f, wide * 0.8f, round);
                    across /= wide * 2f;
                    Vector3 up = Vector3.Cross(along, across).normalized;
                    for (int side = 0; side < 2; side++)
                        for (int k = 0; k <= Half; k++)
                        {
                            float t = (side + k / (float)Half) * Mathf.PI, c = Mathf.Cos(t), q = Mathf.Sin(t);
                            float u = side == 0 ? Mathf.Lerp((1f - c) * 0.5f, k / (float)Half, round) : Mathf.Lerp((1f - c) * 0.5f, 1f - k / (float)Half, round);
                            v.Add(mid + across * (wide * c) + up * (thick * q));
                            nrm.Add((across * (c / wide) + up * (q / thick)).normalized);
                            uv.Add(new Vector2((side == 0 || bothFaces ? 0f : 0.5f) + u * 0.5f, r[i].s / StoleTile));
                        }
                }
                for (int i = 0; i < r.Count - 1; i++)
                    for (int side = 0; side < 2; side++)
                        for (int k = 0; k < Half; k++)
                        {
                            int p = first + i * per + side * (Half + 1) + k, q = p + per;
                            band.Add(p); band.Add(p + 1); band.Add(q); band.Add(p + 1); band.Add(q + 1); band.Add(q);
                        }
            }

            /// <summary>The fringe at an end: little cords of gold off its edge, the way the cloth goes there.</summary>
            public void Fringe(in StoleRow edge, Vector3 way, float sway)
            {
                Vector3 across = edge.a - edge.b;
                float w = across.magnitude;
                if (w < 1e-4f) return;
                Vector3 up = Vector3.Cross(way, across).normalized;
                const int Cords = 11;
                for (int k = 0; k < Cords; k++)
                {
                    float u = (k + 0.5f) / Cords, half = 0.36f / Cords;
                    Vector3 at = Vector3.Lerp(edge.a, edge.b, u), off = way * (StoleFringe * (k % 2 == 0 ? 1f : 0.88f)) + across * ((0.5f - u) * 0.16f) + up * (0.012f * Mathf.Sin(sway + k * 1.3f));
                    for (int side = 0; side < 2; side++)
                    {
                        int first = v.Count;
                        Vector3 face = side == 0 ? up : -up;
                        Add(at + across * half);
                        Add(at - across * half);
                        Add(at + off + across * (half * 0.75f));
                        Add(at + off - across * (half * 0.75f));
                        if (side == 0) { end.Add(first); end.Add(first + 2); end.Add(first + 1); end.Add(first + 1); end.Add(first + 2); end.Add(first + 3); }
                        else { end.Add(first); end.Add(first + 1); end.Add(first + 2); end.Add(first + 1); end.Add(first + 3); end.Add(first + 2); }

                        void Add(Vector3 q)
                        {
                            v.Add(q + face * 0.001f);
                            nrm.Add(face);
                            uv.Add(new Vector2(0.25f, 0.95f));
                        }
                    }
                }
            }

            public void Done()
            {
                mesh.Clear();
                mesh.SetVertices(v);
                mesh.SetNormals(nrm);
                mesh.SetUVs(0, uv);
                mesh.subMeshCount = 2;
                mesh.SetTriangles(band, 0, false);
                mesh.SetTriangles(end, 1, false);
                mesh.RecalculateBounds();
            }
        }

        // ---------------------------------------------------------------- on the bishop

        /// <summary>Where the bishop's body holds it: the ring of its collar, and the axis of its gown.</summary>
        static void StoleWearer(RagdollPawn b, out Vector3 collar, out Vector3 up, out Vector3 fwd, out Vector3 foot, out Vector3 axis)
        {
            Transform head = b.bodies[(int)BodyId.Head].transform, chest = b.bodies[(int)BodyId.Chest].transform, hips = b.bodies[0].transform;
            up = (head.up + chest.up).normalized;
            collar = head.position - head.up * 0.08f;
            fwd = Vector3.ProjectOnPlane(chest.forward, up);
            fwd = fwd.sqrMagnitude > 1e-4f ? fwd.normalized : b.Facing;
            axis = (head.position - hips.position).sqrMagnitude > 1e-4f ? (head.position - hips.position).normalized : Vector3.up;
            foot = hips.position - axis * 0.255f;
        }

        /// <summary>Round the neck: <paramref name="u"/> -1 the left end where it goes over the collar in front, 0 behind the neck, 1 the right one.</summary>
        static void StoleNeck(float u, Vector3 collar, Vector3 up, Vector3 fwd, out Vector3 at, out Vector3 across)
        {
            Vector3 right = Vector3.Cross(up, fwd);
            float s = Mathf.Sign(u), t = Mathf.Abs(u);
            Vector3 p, o;
            if (t < 0.5f)
            {
                float a = t * Mathf.PI;   // 0 behind, 90 degrees at the side
                p = new Vector3(0.122f * Mathf.Sin(a), 0.036f, -0.122f * Mathf.Cos(a));
                o = new Vector3(Mathf.Sin(a), -0.3f, -Mathf.Cos(a));
            }
            else
            {
                // Forward from the side of the neck and down over the collar's edge.
                float k = (t - 0.5f) * 2f;
                p = Bezier(new Vector3(0.122f, 0.036f, 0f), new Vector3(0.112f, 0.042f, 0.085f), new Vector3(0.094f, 0.036f, 0.15f), new Vector3(0.09f, -0.03f, 0.152f), k);
                o = new Vector3(1f, Mathf.Lerp(-0.3f, -0.05f, k), Mathf.Lerp(0f, -0.25f, k));
            }
            p.x *= s;
            o.x *= s;
            at = collar + right * p.x + up * p.y + fwd * p.z;
            across = (right * o.x + up * o.y + fwd * o.z).normalized;

            static Vector3 Bezier(Vector3 a, Vector3 b, Vector3 c, Vector3 d, float t)
            {
                float i = 1f - t;
                return a * (i * i * i) + b * (3f * i * i * t) + c * (3f * i * t * t) + d * (t * t * t);
            }
        }

        // ---------------------------------------------------------------- round the enemy

        /// <summary>The body it goes round: its foot, its axis, how much bigger than its size it is drawn (힘세지기).</summary>
        void StoleCaught(RagdollPawn p, out Vector3 foot, out Vector3 up, out float big)
        {
            Vector3 hips = p.bodies[0].position, chest = p.bodies[(int)BodyId.Chest].position;
            up = (chest - hips).sqrMagnitude > 1e-4f ? (chest - hips).normalized : p.bodies[0].rotation * Vector3.up;
            foot = hips - up * 0.255f;
            big = Mathf.Max(0.3f, GiantScaleOf(p));
            if (Mathf.Abs(big - 1f) > 0.01f)
            {
                Vector3 floor = FloorUnder(p);
                foot = floor + (foot - floor) * big;
            }
        }

        const float StoleTop = 0.375f, StoleLow = 0.215f, StoleTurns = 2.35f;

        /// <summary>The cloth round a piece: where it comes onto him, where it ends, his axis, how thick he is where it comes on.</summary>
        struct StoleWound
        {
            public Vector3 startAt, startAcross, endAt, endAcross, endWay, post;
            public float round;
        }

        /// <summary>The turns round <paramref name="on"/>, from the side it comes from (<paramref name="comes"/>) down his body, each over the next:
        /// <paramref name="reach"/> of them so far (0 to 1), <paramref name="more"/> times round his legs on top of that.</summary>
        StoleWound StoleWrap(RagdollPawn on, Vector3 comes, float reach, float tight, float more, ref float turn0, float d, List<StoleRow> turns)
        {
            StoleCaught(on, out Vector3 foot, out Vector3 post, out float big);
            var h = new StoleWound { post = post, round = RoundAt(on.Piece, StoleTop) * big };
            Vector3 middle = foot + post * (StoleTop * big), toward = Vector3.ProjectOnPlane(comes - middle, post);
            Vector3 zero = Vector3.ProjectOnPlane(Vector3.forward, post).normalized, ninety = Vector3.Cross(post, zero);
            float beta = Mathf.Atan2(Vector3.Dot(toward, ninety), Vector3.Dot(toward, zero));
            turn0 = turn0 < -999f ? beta : turn0 + Mathf.DeltaAngle(turn0 * Mathf.Rad2Deg, beta * Mathf.Rad2Deg) * Mathf.Deg2Rad * (1f - Mathf.Exp(-14f * d));
            float first = turn0 + Mathf.Acos(Mathf.Clamp(h.round / Mathf.Max(0.05f, toward.magnitude), 0f, 0.98f));
            float all = StoleTurns + 1.2f * Mathf.Min(2.5f, more), low = Mathf.Lerp(StoleLow, 0.1f, Mathf.Clamp01(more / 1.5f)), half = StoleWide * 0.5f * Mathf.Lerp(1f, 0.86f, tight);
            const int PerTurn = 20;
            int rows = Mathf.Max(2, Mathf.CeilToInt(all * PerTurn));
            for (int i = 0; i <= rows; i++)
            {
                float tau = i / (float)rows * all * reach, y = Mathf.Lerp(StoleTop, low, tau / all), r = RoundAt(on.Piece, y) * big + 0.016f + 0.006f * (all - tau);
                float slope = (RoundAt(on.Piece, y + 0.04f) - RoundAt(on.Piece, y - 0.04f)) / 0.08f, ang = first + tau * Mathf.PI * 2f;
                Vector3 radial = zero * Mathf.Cos(ang) + ninety * Mathf.Sin(ang), at = foot + post * (y * big) + radial * r, across = (post + radial * slope).normalized;
                turns.Add(new StoleRow { a = at + across * half, b = at - across * half });
                if (i == 0) { h.startAt = at; h.startAcross = across; }
                if (i == rows) { h.endAt = at; h.endAcross = across; h.endWay = ninety * Mathf.Cos(ang) - zero * Mathf.Sin(ang); }
            }
            return h;
        }

        /// <summary>The point <paramref name="gone"/> metres along a line of points.</summary>
        static Vector3 StoleAlong(List<Vector3> way, float gone)
        {
            for (int i = 1; i < way.Count; i++)
            {
                float leg = Vector3.Distance(way[i - 1], way[i]);
                if (gone <= leg || i == way.Count - 1) return Vector3.Lerp(way[i - 1], way[i], leg > 1e-4f ? gone / leg : 1f);
                gone -= leg;
            }
            return way[way.Count - 1];
        }

        /// <summary>
        /// The stole, all the time a bishop is there (called each frame).
        /// </summary>
        void BishopStoleFx(RagdollPawn b)
        {
            kit.Keep(b, "bishop stole", () =>
            {
                StoleMaterials();
                var fx = new Kit.Fx();
                var drawn = new StoleMesh();
                var go = new GameObject("Bishop stole", typeof(MeshFilter), typeof(MeshRenderer));
                go.transform.SetParent(kit.root, false);
                go.GetComponent<MeshFilter>().sharedMesh = drawn.mesh;
                var skin = go.GetComponent<MeshRenderer>();
                skin.sharedMaterials = new[] { stoleBand, stoleEnd };
                skin.shadowCastingMode = ShadowCastingMode.On;
                skin.receiveShadows = false;
                fx.end = () =>
                {
                    if (go != null) Destroy(go);
                    Destroy(drawn.mesh);
                };
                var c = new StoleCloth(StoleRows);
                var segWant = new float[StoleRows];
                var rows = new List<StoleRow>();
                var turns = new List<StoleRow>();
                var route = new List<Vector3>();   // from the hand to him, round what is in between
                float worn = 1f, take = 0f, caught = -1f, turn0 = 0f, wave = Random.Range(0f, 10f), narrow = 1f, rise = 0f, twist = 0f;
                Vector3 whip = default, whipAt = default;
                bool fresh = true;
                Vector3 whirl = default, tipWas = default;
                fx.step = (x, d) =>
                {
                    if (b == null || !kit.Held(x)) return false;
                    var s = Params;
                    var phase = b.BishopCordPhase;
                    float t = b.BishopCordTime;
                    var rope = b.BishopRope;
                    bool hold = rope != null && StoleDraws(rope) && rope.B.piece != null;
                    // Hooked on the course or tied it is drawn there (PawnRushSkillFx.BishopStole.Tied.cs), and its neck is bare until that comes loose. (For
                    // another throw it has another one up its sleeve.)
                    bool away = rope != null ? !hold : phase == CordPhase.None && b.SkillStage != SkillStage.Windup && StoleLent(b);
                    if (skin.enabled == away) skin.enabled = !away;
                    if (away)
                    {
                        fresh = true;
                        return true;
                    }
                    wave += d;
                    Vector3 handL = b.bodies[(int)BodyId.HandL].position, handR = b.bodies[(int)BodyId.HandR].position;
                    StoleWearer(b, out Vector3 collar, out Vector3 up, out Vector3 fwd, out Vector3 foot, out Vector3 axis);
                    Vector3 face = Flat(b.Facing).sqrMagnitude > 1e-4f ? Flat(b.Facing).normalized : Vector3.forward, right = Vector3.Cross(Vector3.up, face);
                    bool aim = phase == CordPhase.None && b.SkillStage == SkillStage.Windup, swing = phase == CordPhase.Swing || (phase == CordPhase.Fly && t < s.ropeFlick),
                        fly = phase == CordPhase.Fly && !swing, back = phase == CordPhase.Rewind || phase == CordPhase.Snap, off = aim || swing || fly || hold || back;
                    if (fresh)
                    {
                        worn = off ? 0f : 1f;
                        take = off ? 1f : 0f;
                    }
                    take = Mathf.MoveTowards(take, off ? 1f : 0f, d / (off ? 0.24f : 0.3f));
                    worn = Mathf.MoveTowards(worn, off ? 0f : 1f, d / (off ? 0.12f : 0.4f));
                    if (!hold) caught = -1f;
                    c.Free();
                    c.cut = -1;
                    c.air = 0.985f;
                    c.fall = 1f;
                    int last = StoleRows - 1;
                    float wide = 1f;
                    // How long each part is, by what it is doing.
                    float hands = 0.3f, run = 0.3f, tail = StoleEndSeg;
                    // (What is on the pattern: the cloth's own length, so that a stretch shows on it.)
                    float runOwn = -1f;

                    if (!off || take < 1f)
                    {
                        // Round the neck; coming off, whipped up over the head into the hands.
                        float e = Mathf.SmoothStep(0f, 1f, take);
                        for (int i = StoleNear; i < StoleOut; i++)
                        {
                            float u = Mathf.Lerp(-1f, 1f, (i - StoleNear) / (float)(StoleOut - 1 - StoleNear));
                            StoleNeck(u, collar, up, fwd, out Vector3 at, out Vector3 across);
                            if (off)
                            {
                                Vector3 to = Vector3.Lerp(handL, handR, Mathf.Clamp01((i - StoleNear) / (float)(StoleHand - StoleNear)));
                                at = Vector3.Lerp(at, to, e) + up * (Mathf.Sin(e * Mathf.PI) * 0.62f * (1f - u * u));
                                c.Goal(i, at, across, i == StoleNear || i == StoleHand ? 1f : 0.8f * (1f - e));
                            }
                            else c.Goal(i, at, across, worn >= 1f ? 1f : Mathf.Lerp(0.2f, 0.75f, worn));
                        }
                        hands = StoleNeckLong * (StoleHand - StoleNear) / (StoleOut - 1f - StoleNear);
                        run = StoleNeckLong - hands;
                    }
                    if (aim)
                    {
                        hands = 0.36f;
                        run = 0.3f;
                        if (take >= 1f)
                        {
                            c.Goal(StoleNear, handL, Grip(handL, handR), 1f, 0.5f);
                            c.Goal(StoleHand, handR, Grip(handR, handL), 1f, 0.5f);
                        }
                    }
                    else if (swing)
                    {
                        // Round over the head: the cloth runs after the hand along its circle, wider and wider, its face outward.
                        float grow = phase == CordPhase.Swing ? Mathf.Clamp01(t / 0.3f) : 1f, whip = phase == CordPhase.Fly ? Mathf.Clamp01(t / Mathf.Max(0.02f, s.ropeFlick)) : 0f;
                        float go0 = RagdollPawn.CordRound(s, phase == CordPhase.Swing ? t : s.ropeSwing) * 360f + 110f * whip;
                        hands = 0.14f;
                        run = Mathf.Lerp(0.35f, 1.75f, grow);
                        c.air = 0.97f;
                        c.fall = 0.35f;
                        Vector3 mid = b.Hips.position + Vector3.up * 0.98f;
                        c.Goal(StoleHand, handR, Vector3.up, 1f, 0.5f);
                        whirl = handR;
                        for (int i = StoleHand + 1; i <= last; i++)
                        {
                            float gone = (Mathf.Min(i, StoleOut - 1) - StoleHand) / (float)(StoleOut - 1 - StoleHand) * run + Mathf.Max(0, i - StoleOut + 1) * StoleEndSeg;
                            float outward = Mathf.Lerp(0.2f, 0.8f, Mathf.Clamp01(gone / 0.55f)) + 0.05f * Mathf.Sin(gone * 9f - wave * 11f);
                            float ang = (go0 + 12f) * Mathf.Deg2Rad - gone / 0.8f;
                            Vector3 way = right * Mathf.Cos(ang) + face * Mathf.Sin(ang);
                            Vector3 at = mid + way * outward + Vector3.up * (0.16f - 0.1f * gone * gone / 3f + 0.06f * Mathf.Sin(gone * 6f - wave * 14f));
                            Vector3 across = (Vector3.up * 0.9f + way * (0.35f + 0.55f * Mathf.Sin(gone * 7f - wave * 9f))).normalized;
                            c.Goal(i, at, across, Mathf.Lerp(0.1f, 0.75f, grow));
                        }
                        tipWas = c.Mid(StoleOut - 1);
                    }
                    else if (fly)
                    {
                        // Out along a flat arc, the broad end first, the rest running after it in a spiral that shows both its sides.
                        Vector3 tip = b.BishopCordTip, from = b.LassoHands;
                        var aimed = b.BishopCordAim;
                        float total = aimed != null ? Vector3.Distance(from, aimed.LassoBelly) : b.BishopCordThrown;
                        float gone = Mathf.Clamp01(Vector3.Distance(from, tip) / Mathf.Max(0.5f, total));
                        tip += Vector3.up * (1.1f * Mathf.Sqrt(gone) * (1f - gone) * Mathf.Clamp01(total / 3f));
                        float leave = Mathf.Clamp01((t - s.ropeFlick) / 0.1f);
                        tip = Vector3.Lerp(tipWas, tip, leave * (2f - leave));
                        Vector3 along = tip - handR;
                        float span = Mathf.Max(0.2f, along.magnitude);
                        along /= span;
                        Vector3 side = Vector3.Cross(Vector3.up, along);
                        side = side.sqrMagnitude > 1e-4f ? side.normalized : right;
                        Vector3 high = Vector3.Cross(along, side);
                        hands = 0.14f;
                        run = span;
                        c.fall = 0.3f;
                        wide = Mathf.Lerp(1.15f, 0.9f, Mathf.Clamp01((span - 1.8f) / 3f));
                        c.Goal(StoleHand, handR, Vector3.up, 1f, 0.5f);
                        for (int i = StoleHand + 1; i <= last; i++)
                        {
                            float u = (i - StoleHand) / (float)(StoleOut - 1 - StoleHand), bow = Mathf.Clamp01(4f * u * (1f - u)), far = Mathf.Max(0f, i - StoleOut + 1) * StoleEndSeg;
                            Vector3 at = Vector3.LerpUnclamped(handR, tip, Mathf.Min(1f, u)) + along * far + Vector3.down * (0.04f * span * bow);
                            float ph = Mathf.Min(1f, u) * span * 4.2f - wave * 24f;
                            at += side * ((0.09f * bow + far * 0.25f) * Mathf.Sin(ph)) + high * ((0.07f * bow + far * 0.2f) * Mathf.Cos(ph));
                            float roll = (1f - Mathf.Min(1f, u)) * span * 1.7f - wave * 9f;
                            c.Goal(i, at, high * Mathf.Cos(roll) + side * Mathf.Sin(roll), 0.85f, wide);
                        }
                        twist = Mathf.Repeat(span * 1.7f - wave * 9f, Mathf.PI * 2f);
                    }
                    turns.Clear();
                    if (hold)
                    {
                        var on = rope.B.piece;
                        if (caught < 0f)
                        {
                            caught = 0f;
                            turn0 = -1000f;
                        }
                        caught += d;
                        // The hand nearer him has it; the other holds its end while the bishop faces him.
                        Vector3 toHim = on.LassoBelly - b.LassoHands;
                        bool rightHas = Vector3.Dot(handR - handL, toHim) > -0.02f;
                        Vector3 near = rightHas ? handR : handL, rear = rightHas ? handL : handR;
                        bool both = Vector3.Dot(Flat(b.Facing), Flat(toHim).normalized) > 0.2f;
                        // Where it comes to his body, and round it: a cloth that is pulled leaves it along its side.
                        float reach = 0.3f * (1f - Mathf.Pow(1f - Mathf.Clamp01(caught / 0.32f), 2f)) / 0.3f;
                        float stretched = Mathf.Max(0f, rope.Stretch), tight = Mathf.Clamp01(stretched / 1.6f);
                        var path = rope.Path;
                        bool bent = rope.Bends > 0 && path.Count > 2;
                        var h = StoleWrap(on, bent ? path[path.Count - 2] : near, reach, tight, Mathf.Abs(rope.Turns), ref turn0, d, turns);
                        Vector3 startAt = h.startAt, startAcross = h.startAcross, endAt = h.endAt, endAcross = h.endAcross, endWay = h.endWay, post = h.post;
                        float r0 = h.round;
                        c.cut = StoleOut - 1;
                        // Between the hands and him: as long as it is let out, longer as it is stretched, thinner the more.
                        route.Clear();
                        route.Add(near);
                        if (bent) for (int i = 1; i < path.Count - 1; i++) route.Add(path[i]);
                        route.Add(startAt);
                        float span = 0f, own = Mathf.Max(0.3f, rope.Rest - r0);
                        for (int i = 1; i < route.Count; i++) span += Vector3.Distance(route[i - 1], route[i]);
                        runOwn = Mathf.Min(own, span / 1.02f);
                        run = bent ? span * 1.002f : Mathf.Max(span * 1.002f, own);   // (round a corner it is always drawn straight)
                        float pull = Mathf.Max(1f, span / own);
                        wide = Mathf.Clamp(1.25f / Mathf.Sqrt(pull), 0.8f, 1.25f);   // (never so thin that it looks like a rope)
                        narrow = Mathf.Lerp(narrow, wide, 1f - Mathf.Exp(-20f * d));
                        twist = Mathf.MoveTowards(twist, 0f, 26f * d);
                        hands = both ? Vector3.Distance(near, rear) + 0.03f : 0.14f;
                        Vector3 lead = (route[1] - near).normalized, acrossHand = Vector3.ProjectOnPlane(Vector3.up, lead).normalized;
                        c.Goal(StoleHand, near, acrossHand, 1f, 0.45f);
                        if (both) c.Goal(StoleNear, rear, acrossHand, 1f, 0.45f);
                        c.Goal(StoleOut - 1, startAt, startAcross, 1f, narrow);
                        bool taut = span > own * 0.99f;
                        // Swung round, the cloth lags behind in a bow.
                        Vector3 reachNow = startAt - near;
                        Vector3 side0 = b.BishopCordPhase == CordPhase.Slam && whipAt.sqrMagnitude > 0f && d > 1e-4f
                            ? Vector3.ClampMagnitude(Vector3.ProjectOnPlane((reachNow - whipAt) / d, lead) * 0.022f, 0.34f) : Vector3.zero;
                        whip = Vector3.Lerp(whip, side0, 1f - Mathf.Exp(-22f * d));
                        whipAt = reachNow;
                        if (taut || bent || caught < 0.12f)
                        {
                            // Taut: straight, trembling; plucked back it swings (the cloth's own weight does the rest).
                            float hum = 0.004f + 0.008f * tight;
                            for (int i = StoleHand + 1; i < StoleOut - 1; i++)
                            {
                                float u = (i - StoleHand) / (float)(StoleOut - 1 - StoleHand);
                                Vector3 at = (bent ? StoleAlong(route, u * span) : Vector3.Lerp(near, startAt, u)) + Vector3.up * (hum * Mathf.Sin(wave * 70f + u * 9f) * Mathf.Sin(u * Mathf.PI));
                                at -= whip * Mathf.Sin(u * Mathf.PI);
                                float roll = twist * (1f - u);
                                Vector3 across = Quaternion.AngleAxis(roll * Mathf.Rad2Deg, lead) * Vector3.Slerp(acrossHand, startAcross, u);
                                c.Goal(i, at, across, bent ? 0.8f : 0.35f, narrow);
                            }
                            // Round a corner: the row nearest to it lies right on it.
                            float gone = 0f;
                            for (int k = 1; k < route.Count - 1; k++)
                            {
                                gone += Vector3.Distance(route[k - 1], route[k]);
                                int i = Mathf.Clamp(StoleHand + Mathf.RoundToInt(gone / span * (StoleOut - 1 - StoleHand)), StoleHand + 1, StoleOut - 2);
                                c.Goal(i, route[k], Vector3.Slerp(acrossHand, startAcross, gone / span), 1f, narrow);
                            }
                        }
                        // The broad end: flung round him as it winds on, then hanging off the last turn.
                        float left = 1f - reach;
                        tail = 0.062f + 0.15f * left;
                        c.Goal(StoleOut, endAt, endAcross, 1f);
                        for (int i = StoleOut + 1; i <= last; i++)
                        {
                            float far = (i - StoleOut) * tail;
                            if (left > 0.02f) c.Goal(i, endAt + endWay * far + Vector3.up * (0.05f * Mathf.Sin(far * 8f - wave * 20f)), endAcross, 0.9f);
                            else if (i == StoleOut + 1) c.Goal(i, endAt + (endWay * 0.8f + post * -0.45f).normalized * far, endAcross, 0.6f);
                        }
                    }
                    else narrow = Mathf.Lerp(narrow, 1f, 1f - Mathf.Exp(-12f * d));
                    if (back)
                    {
                        // Let go: it snaps back into the hand.
                        float span = Vector3.Distance(handR, b.BishopCordTip);
                        hands = 0.14f;
                        run = Mathf.Max(0.35f, span * 1.12f);
                        c.Goal(StoleHand, handR, Vector3.up, 1f, 0.5f);
                        c.Goal(StoleOut - 1, b.BishopCordTip, Vector3.up, 0.9f);
                    }

                    // The lengths follow, not in a jump.
                    float quick = fresh ? 1f : 1f - Mathf.Exp(-(fly || hold ? 60f : 16f) * d);
                    for (int i = 0; i < StoleRows; i++)
                    {
                        segWant[i] = i < StoleNear ? StoleEndSeg : i < StoleHand ? hands / (StoleHand - StoleNear) : i < StoleOut - 1 ? run / (StoleOut - 1 - StoleHand) : tail;
                        c.seg[i] = Mathf.Lerp(c.seg[i], segWant[i], quick);
                        float broad = Mathf.Max(1f - i / (float)StolePanel, 1f - (last - i) / (float)StolePanel);
                        c.wide[i] = Mathf.Lerp(StoleWide, StoleEndWide, Mathf.SmoothStep(0f, 1f, broad)) * (i >= StoleHand && i < StoleOut ? Mathf.Min(wide, narrow) : 1f);
                    }
                    if (fresh)
                    {
                        // From nothing: hanging straight down off where it is held.
                        for (int i = 0; i < StoleRows; i++)
                            if (c.soft[i] <= 0f)
                            {
                                bool left = i < StoleNear;
                                StoleNeck(left ? -1f : 1f, collar, up, fwd, out Vector3 at, out Vector3 across);
                                c.Goal(i, at - up * ((left ? StoleNear - i : i - StoleOut + 1) * StoleEndSeg) + fwd * 0.02f, across, 0f);
                            }
                        c.Snap();
                        fresh = false;
                    }
                    else if (!off && (c.Mid(StoleHand) - collar).sqrMagnitude > 16f) fresh = true;   // it came back somewhere else
                    float ground = Kit.FloorUnder(b.Hips.position, 0.6f).y + 0.012f;
                    c.Step(d, KeepOut);

                    // ---- drawn
                    rows.Clear();
                    float sum = 0f;
                    for (int i = 0; i < StoleOut; i++) Sim(i, i == StoleOut - 1);
                    int firstTurn = rows.Count;
                    if (turns.Count > 0)
                    {
                        // (the row it comes on with is the cloth's own last one)
                        for (int i = 1; i < turns.Count; i++)
                        {
                            sum += Vector3.Distance((turns[i].a + turns[i].b) * 0.5f, (turns[i - 1].a + turns[i - 1].b) * 0.5f);
                            var q = turns[i];
                            q.s = sum;
                            rows.Add(q);
                        }
                    }
                    int panel = StolePanel * Sub;
                    for (int i = turns.Count > 0 ? StoleOut + 1 : StoleOut; i < StoleRows; i++) Sim(i, i == last);
                    // (the pattern lies still at the far end: what runs out comes out of the hand)
                    for (int i = 0; i < rows.Count; i++)
                    {
                        var q = rows[i];
                        q.s = sum - q.s;
                        rows[i] = q;
                    }
                    drawn.Begin();
                    int lastRow = rows.Count - 1;
                    drawn.Strip(rows, 0, panel, -1);
                    drawn.Strip(rows, panel, lastRow - panel, 0);
                    drawn.Strip(rows, lastRow - panel, lastRow, 1);
                    drawn.Fringe(rows[0], Way(0, 2), wave * 5f);
                    drawn.Fringe(rows[lastRow], Way(lastRow, lastRow - 2), wave * 5f + 2f);
                    drawn.Done();
                    return true;

                    Vector3 Way(int at, int fromRow) => ((rows[at].a + rows[at].b) - (rows[fromRow].a + rows[fromRow].b)).normalized;

                    // A row of the cloth, and what lies between it and the next one, rounded.
                    void Sim(int i, bool lastOne)
                    {
                        int next = Mathf.Min(i + 1, last), after = Mathf.Min(i + 2, last), before = Mathf.Max(i - 1, 0);
                        if (c.cut >= 0)
                        {
                            if (i <= c.cut) { next = Mathf.Min(next, c.cut); after = Mathf.Min(after, c.cut); }
                            else before = Mathf.Max(before, c.cut + 1);
                        }
                        float own = i >= StoleHand && i < StoleOut - 1 && runOwn > 0f ? runOwn / (StoleOut - 1 - StoleHand) : Vector3.Distance(c.Mid(i), c.Mid(next));
                        for (int j = 0; j < (lastOne ? 1 : Sub); j++)
                        {
                            float q = j / (float)Sub;
                            rows.Add(new StoleRow { a = StoleRound(c.a[before], c.a[i], c.a[next], c.a[after], q), b = StoleRound(c.b[before], c.b[i], c.b[next], c.b[after], q), s = sum + own * q });
                        }
                        if (!lastOne) sum += own;
                    }

                    // Off the gown and off the floor.
                    Vector3 KeepOut(Vector3 q)
                    {
                        float y = Vector3.Dot(q - foot, axis);
                        if (y > 0f && y < 0.56f)
                        {
                            Vector3 o = q - foot - axis * y;
                            float r = RoundAt(PieceKind.Bishop, y) + 0.012f, m = o.magnitude;
                            if (m < r && m > 1e-4f) q += o * ((r - m) / m);
                        }
                        if (q.y < ground && q.y > ground - 0.5f) q.y = ground;
                        return q;
                    }
                };
                return fx;

                static Vector3 Grip(Vector3 at, Vector3 other)
                {
                    Vector3 w = Vector3.ProjectOnPlane(Vector3.up, (other - at).normalized);
                    return w.sqrMagnitude > 1e-4f ? w.normalized : Vector3.up;
                }
            });
        }

        // ---------------------------------------------------------------- 패대기 (RagdollPawn.StoleSlam.cs)

        /// <summary>Swung round: a purple streak after him, dust from under the bishop's turning feet.</summary>
        void StoleWhirlFx(SkillFxEvent e)
        {
            var him = e.target;
            var by = e.by;
            float until = Clock + e.size;
            foreach (var part in new[] { BodyId.Head, BodyId.Hips, BodyId.FootL }) StoleStreak(him, part, until);
            if (by == null) return;
            float next = 0f;
            kit?.Run(e.size, (fx, d) =>
            {
                if (by == null || by.BishopCordPhase != CordPhase.Slam) return false;
                if ((next -= d) > 0f || !by.Grounded) return true;
                next = 0.13f;
                RealLowDust(FloorUnder(by), 0.42f, 0.17f, 4, 0.2f);
                return true;
            });
        }

        static readonly Kit.Palette StoleAir = new Kit.Palette("#B48AE0", "#E9DBFA", "#9A6CCB", "#8A5CC0");

        /// <summary>A thin line in the air where a part of him went by.</summary>
        void StoleStreak(RagdollPawn him, BodyId part, float until)
        {
            var body = him != null ? him.bodies[(int)part] : null;
            if (kit == null || body == null) return;
            var strip = new Kit.Strip(kit, StoleAir) { coreShare = 0.55f, inkShare = 0f };
            var pts = new List<Vector3>();
            var times = new List<float>();
            kit.Run(30f, (fx, d) =>
            {
                bool on = body != null && Clock < until;
                if (on)
                {
                    pts.Add(body.position);
                    times.Add(fx.age);
                }
                while (times.Count > 0 && fx.age - times[0] > 0.15f) { pts.RemoveAt(0); times.RemoveAt(0); }
                if (pts.Count < 2)
                {
                    strip.Hide();
                    return on;
                }
                strip.Build(pts, i => (part == BodyId.Hips ? 0.15f : 0.08f) * i / Mathf.Max(1f, pts.Count - 1f), kit.Eye);
                strip.opacity = 0.6f;
                strip.Apply();
                return true;
            }).strips.Add(strip);
        }

        /// <summary>Into the wall: splinters and dust off it, dust down it as he slides, a thump as he lands under it.</summary>
        void StoleWallFx(SkillFxEvent e)
        {
            var him = e.target;
            Vector3 off = -e.dir, wall = e.at + e.dir * 0.24f;
            RealChips(wall, off + Vector3.up * 0.3f, FloorColor(e.at), 14, 3.6f);
            RealPuff(wall, CmDust, 7, 0.34f, 0.34f, 0.5f, 0.3f, off * 0.6f);
            RealChips(e.at, off + Vector3.up * 0.5f, BodyColor(him), 6, 3.4f, 1.2f);
            HitStop(6f * Frame);
            Shake(0.2f, 12f * Frame);
            float stick = Params != null ? Params.stoleStick : 0.6f, next = 0f;
            bool down = false;
            kit?.Run(stick + 0.8f, (fx, d) =>
            {
                if (him == null || Vector3.Dot(him.Hips.position - e.at, off) > 0.7f || Flat(him.Hips.position - e.at).magnitude > 1.2f) return false;   // (pulled off it)
                Vector3 floor = FloorUnder(him);
                if (him.Hips.position.y - floor.y < 0.34f)
                {
                    if (!down) RealLowDust(floor, 0.8f, 0.2f, 8, 0.2f);
                    down = true;
                    return false;
                }
                if ((next -= d) > 0f || fx.age < stick * 0.45f) return true;
                next = 0.07f;
                RealPuff(him.Hips.position + e.dir * 0.2f + Vector3.up * 0.2f, CmDust, 1, 0.08f, 0.16f, 0.35f, 0.1f, off * 0.4f);
                return true;
            });
        }

        const int Sub = 3;                    // drawn rows between two rows of the cloth
        const float StoleNeckLong = 0.8f;     // round the neck from collar edge to collar edge (m)
    }
}
