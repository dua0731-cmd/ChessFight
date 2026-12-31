using System;
using System.Collections.Generic;
using ChessFight.Game;
using ChessFight.Network;
using UnityEngine;
using UnityEngine.Rendering;
using Kit = ChessFight.RagdollLab.SkillInkKit;
using M = ChessFight.RagdollLab.QueenBladeFx;
using T = ChessFight.RagdollLab.QueenBladeTuning;
using Random = UnityEngine.Random;

namespace ChessFight.RagdollLab
{
    /// <summary>
    /// R1252: what is round the queen in her combo (PawnRushSkillFx.QueenBlade.cs has her and her sword). dy 12-30 20:25, "더 멋있고 화려하게": the
    /// day goes; a chessboard of light spreads out from under her feet; the file before her fills with gold; she has passed; every sound
    /// is gone; and the whole file goes off. The queen is grand, the struck are funny.
    /// </summary>
    public partial class PawnRushSkillFx
    {
        Texture2D texQbEdge, texQbFill, texQbLine, texQbThread, texQbPlain;
        Material matQbFill, matQbLine, matQbThread, matQbEcho, matQbGiant, matQbGiantIn;

        void EnsureQbShow()
        {
            if (texQbEdge != null) return;
            // The light along the blade's edges: keen at the steel, licking off it.
            texQbEdge = Tex(64, 32, TextureWrapMode.Clamp, (u, v) => White(Mathf.Clamp01(0.75f * Mathf.Exp(-v * 7f) + 0.5f * Mathf.Pow(1f - v, 1.6f) * Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(v / 0.08f)))
                                                                              * Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(u / 0.12f))));
            // A square: lit evenly, a little more towards its rim.
            texQbFill = Tex(64, 64, TextureWrapMode.Clamp, (u, v) =>
            {
                float e = Mathf.Min(Mathf.Min(u, 1f - u), Mathf.Min(v, 1f - v));
                float c = Mathf.Lerp(1f, 0.62f, Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(e / 0.42f)));
                byte l = (byte)(255f * c);
                return new Color32(l, l, l, (byte)(255f * Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((e - 0.008f) / 0.018f))));
            });
            // ...and the line round it: keen, a soft glow off it to both sides.
            texQbLine = Tex(128, 128, TextureWrapMode.Clamp, (u, v) =>
            {
                float e = Mathf.Min(Mathf.Min(u, 1f - u), Mathf.Min(v, 1f - v)) - 0.022f;
                return White(Mathf.Clamp01(Mathf.Exp(-Sq(e / 0.011f)) + 0.30f * Mathf.Exp(-Mathf.Abs(e) / 0.05f)) * Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((e + 0.022f) / 0.012f)));
            });
            // A thread of light (u along it, v across).
            texQbThread = Tex(128, 32, TextureWrapMode.Clamp, (u, v) =>
            {
                float x = Mathf.Abs(v - 0.5f) * 2f;
                return White((Mathf.Exp(-Sq(x / 0.10f)) + 0.35f * Mathf.Exp(-Sq(x / 0.42f))) * Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(Mathf.Min(u, 1f - u) / 0.04f)));
            });
            texQbPlain = Tex(4, 4, TextureWrapMode.Clamp, (u, v) => White(1f));
            matQbFill = Glow(texQbFill, opacity: 0.93f);
            matQbLine = Glow(texQbLine);
            matQbThread = Glow(texQbThread);
            matQbEcho = Glow(texQbPlain, opacity: 0.35f, rim: 0.8f, rimPower: 1.4f);
            matQbGiant = Glow(texQbPlain, opacity: 0.30f, noise: 0.35f, noiseST: new Vector4(1.5f, 1.2f, 0.03f, -0.35f), rim: 0.95f, rimPower: 2.5f);
            matQbGiantIn = Glow(texQbPlain, opacity: 0.55f, noise: 0.5f, noiseST: new Vector4(2f, 1.6f, -0.04f, -0.5f));
        }

        void DestroyQbShow()
        {
            foreach (var t in new[] { texQbEdge, texQbFill, texQbLine, texQbThread, texQbPlain })
                if (t != null) Destroy(t);
        }

        /// <summary>Four-cornered pieces of light (Skill Glow) in one mesh, made anew each frame.</summary>
        sealed class QbSheet
        {
            readonly GameObject go;
            readonly Mesh mesh;
            readonly MeshRenderer r;
            readonly MaterialPropertyBlock b = new MaterialPropertyBlock();
            readonly List<Vector3> v = new List<Vector3>();
            readonly List<Vector2> uv = new List<Vector2>();
            readonly List<Color> tint = new List<Color>();
            readonly List<int> tri = new List<int>();

            public QbSheet(PawnRushSkillFx o, Material m, string name, int order = 0, bool solid = false)
            {
                go = new GameObject(name);
                go.transform.SetParent(o.root, false);
                mesh = new Mesh { name = name, hideFlags = HideFlags.HideAndDontSave };
                mesh.MarkDynamic();
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                r = go.AddComponent<MeshRenderer>();
                r.sharedMaterial = m;
                r.sortingOrder = order;
                r.shadowCastingMode = solid ? ShadowCastingMode.On : ShadowCastingMode.Off;
                r.receiveShadows = solid;
                r.enabled = false;
            }

            public void Begin()
            {
                v.Clear();
                uv.Clear();
                tint.Clear();
                tri.Clear();
            }

            /// <summary>...one colour at a and b2, another at c and d.</summary>
            public void Quad(Vector3 a, Vector3 b2, Vector3 c, Vector3 d, Color near, Color away)
            {
                Quad(a, b2, c, d, near);
                tint[tint.Count - 1] = tint[tint.Count - 2] = away;
            }

            /// <summary>...a colour of its own at every corner.</summary>
            public void Quad(Vector3 a, Vector3 b2, Vector3 c, Vector3 d, Color ca, Color cb, Color cc, Color cd)
            {
                Quad(a, b2, c, d, ca);
                int n = tint.Count;
                tint[n - 3] = cb;
                tint[n - 2] = cc;
                tint[n - 1] = cd;
            }

            public void Quad(Vector3 a, Vector3 b2, Vector3 c, Vector3 d, Color at)
            {
                int i = v.Count;
                v.Add(a); v.Add(b2); v.Add(c); v.Add(d);
                uv.Add(new Vector2(0f, 0f)); uv.Add(new Vector2(0f, 1f)); uv.Add(new Vector2(1f, 1f)); uv.Add(new Vector2(1f, 0f));
                for (int k = 0; k < 4; k++) tint.Add(at);
                tri.Add(i); tri.Add(i + 1); tri.Add(i + 2);
                tri.Add(i); tri.Add(i + 2); tri.Add(i + 3);
            }

            public void End(float bright = 1f, float opacity = -1f)
            {
                r.enabled = v.Count > 0 && bright > 0.003f;
                if (!r.enabled) return;
                mesh.Clear();
                mesh.SetVertices(v);
                mesh.SetUVs(0, uv);
                mesh.SetColors(tint);
                mesh.SetTriangles(tri, 0);
                mesh.RecalculateNormals();
                mesh.RecalculateBounds();
                b.SetColor("_Color", new Color(bright, bright, bright, 1f));
                if (opacity >= 0f) b.SetFloat("_Opacity", opacity);
                r.SetPropertyBlock(b);
            }

            public void Hide() => r.enabled = false;

            public void Destroy()
            {
                if (go != null) UnityEngine.Object.Destroy(go);
                if (mesh != null) UnityEngine.Object.Destroy(mesh);
            }
        }

        // ---------------------------------------------------------------- the board of light

        /// <summary>The floor's height and slope under <paramref name="from"/> (pieces left out). False: none within <paramref name="down"/>.</summary>
        static bool QbGround(Vector3 from, float down, out Vector3 at, out Vector3 up)
        {
            int n = Physics.RaycastNonAlloc(from, Vector3.down, stgHits, down, ~0, QueryTriggerInteraction.Ignore);
            float best = float.MaxValue;
            at = from;
            up = Vector3.up;
            for (int i = 0; i < n; i++)
            {
                var hit = stgHits[i];
                if (hit.distance >= best || hit.collider == null || RagdollPawn.QcIsWall(hit.collider) || hit.collider.GetComponentInParent<RagdollPawn>() != null) continue;
                best = hit.distance;
                at = hit.point;
                up = hit.normal;
            }
            return best < float.MaxValue && up.y > 0.55f;
        }

        sealed class QbBoard
        {
            struct Cell
            {
                public Vector3 at, right, ahead, up;
                public bool black, file;
                public int rank, col;
                public float dist, off;
                /// <summary>(The second blow:) when it is marked, in ranks; how high it shoots up.</summary>
                public float order, tall;
            }

            readonly List<Cell> cells = new List<Cell>();
            readonly QbSheet fill, line;
            public readonly Vector3 foot, dir, right;
            /// <summary>When it was laid; when the file went white, went still and went off; when it goes (all on the effects' clock, -1 not yet).</summary>
            public float born, goAt = -1f, stillAt = -1f, burstAt = -1f, leaveAt = -1f;
            /// <summary>How many of the file's ranks have filled with gold; how far the file goes (m).</summary>
            public float charge = -1f, far = T.OpenFar;
            /// <summary>Not drawn: another look goes by its squares only. With less force (A).</summary>
            public bool hidden, soft;
            /// <summary>The second blow's: its dark squares are what fills, and shoots up as blocks (QbBlock).</summary>
            public bool takes;
            /// <summary>How it is laid: before her; all round her (the third blow's: what fills are the eight lines from her square, order: the
            /// lines by turns); round (the fourth's); long (the fifth's).</summary>
            public enum Lie { Before, Star, Round, Long }
            public readonly bool star, falls, mate;
            /// <summary>(The fourth's:) where the shadow is on it, how wide; there it breaks.</summary>
            public Vector3 hole;
            public float holeSize;
            readonly float most;
            QbSheet block, shine;
            readonly PawnRushSkillFx o;

            public QbBoard(PawnRushSkillFx o, Vector3 foot, Vector3 dir, float now, Lie lie = Lie.Before)
            {
                star = lie == Lie.Star;
                falls = lie == Lie.Round;
                mate = lie == Lie.Long;
                bool all = star || falls;
                if (mate) far = T.MateFar;
                this.o = o;
                this.foot = foot;
                this.dir = dir;
                born = now;
                right = Vector3.Cross(Vector3.up, dir);
                fill = new QbSheet(o, o.matQbFill, "Queen's board", -4);
                line = new QbSheet(o, o.matQbLine, "Queen's board lines", -3);
                for (int r = all ? -T.Star : 0; r <= (all ? T.Star : mate ? T.MateRanks : T.RanksAhead); r++)
                    for (int c = all ? -T.Star : mate ? -T.MateFiles : -T.FilesLeft; c <= (all ? T.Star : mate ? T.MateFiles : T.FilesRight); c++)
                    {
                        if (falls && new Vector2(r, c).magnitude > T.Star + 0.6f) continue;
                        Vector3 mid = foot + dir * (r * T.Square) + right * (c * T.Square);
                        if (!QbGround(mid + Vector3.up * 2.3f, 4.8f, out var at, out var up)) continue;
                        // (Off the edge of the floor on one side: no square there.)
                        var cell = new Cell
                        {
                            at = at, up = up, right = Vector3.ProjectOnPlane(right, up).normalized, ahead = Vector3.ProjectOnPlane(dir, up).normalized,
                            black = ((r + c) & 1) != 0, file = c >= -1 && c <= 1, rank = r, col = c,
                            dist = new Vector2(r, c).magnitude, off = Mathf.Max(0f, Mathf.Abs(c) - 1f),
                            order = r + 0.85f * ((r & 1) == 0 ? c + T.FilesLeft : T.FilesRight - c) / (T.FilesLeft + T.FilesRight), tall = T.TakeTall * Random.Range(0.80f, 1.18f),
                        };
                        if (star)
                        {
                            int l = Mathf.Abs(r), w = Mathf.Abs(c), ring = Mathf.Max(l, w);
                            cell.file = l == 0 || w == 0 || l == w;
                            cell.off = Mathf.Min(Mathf.Min(l, w), Mathf.Abs(l - w));
                            // (Which of the eight, clockwise from the one ahead; the square she stands on goes with the first.)
                            int way = Mathf.RoundToInt(Mathf.Repeat(Mathf.Atan2(c, r) * Mathf.Rad2Deg, 360f) / 45f) % 8;
                            cell.order = ring == 0 ? -0.6f : way + 0.16f * (ring - 1);
                        }
                        most = Mathf.Max(most, cell.dist);
                        cells.Add(cell);
                    }
            }

            public Vector3 Floor(int rank, int col)
            {
                foreach (var c in cells)
                    if (c.rank == rank && c.col == col) return c.at;
                return foot + dir * (rank * T.Square) + right * (col * T.Square);
            }

            /// <summary>Is there a square there, up to where she goes?</summary>
            public bool Has(int rank, int col)
            {
                foreach (var c in cells)
                    if (c.rank == rank && c.col == col) return rank * T.Square <= far + 0.3f;
                return false;
            }

            public void Step(float now, float left)
            {
                if (hidden) return;
                if (takes && block == null)
                {
                    block = new QbSheet(o, o.qbBlockMat, "Queen's blocks", 0, true);
                    shine = new QbSheet(o, o.matQbPaint, "Light on the blocks", 1);
                }
                block?.Begin();
                shine?.Begin();
                fill.Begin();
                line.Begin();
                float half = T.Square * 0.5f, charged = Mathf.Clamp01(charge / 3f);
                float go = goAt >= 0f ? now - goAt : -1f, still = stillAt >= 0f ? now - stillAt : -1f, burst = burstAt >= 0f ? now - burstAt : -1f, leave = leaveAt >= 0f ? now - leaveAt : -1f;
                foreach (var c in cells)
                {
                    float age = now - born - c.dist * 0.052f;
                    if (age <= 0f) continue;
                    float size = Mathf.Lerp(0.35f, 1f, Kit.EaseOutBack(Mathf.Clamp01(age / 0.24f))), flash = Mathf.Exp(-age * 7f);
                    if (leave >= 0f)
                    {
                        float off = Mathf.Clamp01((leave - (most - c.dist) * 0.035f) / 0.18f);
                        if (off >= 1f) continue;
                        size *= 1f - off * off;
                    }
                    bool file = takes ? c.black : !falls && c.file && c.rank * T.Square <= far + 0.3f;
                    float turn = 0f, gap = 0f;
                    float place = takes || star ? c.order : c.rank;
                    Color body = c.black ? new Color(0.030f, 0.022f, 0.052f) : new Color(0.62f, 0.54f, 0.40f), edge = new Color(1f, 0.70f, 0.30f) * 0.62f;
                    body += new Color(1f, 0.85f, 0.55f) * (flash * (c.black ? 0.5f : 1.3f));
                    edge += new Color(1f, 0.85f, 0.55f) * (2.2f * flash);
                    float hop = 0.07f * Mathf.Sin(Mathf.Clamp01(age / 0.24f) * Mathf.PI);
                    if (file)
                    {
                        // It fills with gold, square by square.
                        float q = Mathf.Clamp01((charge - place) * 1.4f), front = Mathf.Exp(-Sq((charge - place - 0.5f) / 0.8f)) * (charge < (mate ? T.MateRanks + 2.5f : T.RanksAhead + 2.5f) ? 1f : 0f);
                        body = Color.Lerp(body, c.black ? new Color(0.52f, 0.20f, 0.018f) : new Color(1.35f, 0.80f, 0.22f), q) + new Color(1f, 0.75f, 0.35f) * (0.9f * front);
                        edge = Color.Lerp(edge, new Color(2.3f, 1.45f, 0.5f), q);
                        hop += 0.05f * front;
                    }
                    else
                    {
                        body *= 1f - (takes || star || mate ? 0.72f : 0.45f) * charged;
                        if (takes || star || mate) edge *= 1f - 0.6f * charged;
                    }
                    if (go >= 0f && file)
                    {
                        float w = Mathf.Exp(-go * 7f);
                        body += new Color(2.6f, 2.3f, 1.7f) * w;
                        edge += new Color(2.5f, 2.2f, 1.6f) * w;
                    }
                    if (still >= 0f && burst < 0f)
                    {
                        // The breath is held: all of it sinks into the dark but the file's own lines.
                        float k = Smooth01(still / 0.18f);
                        if (soft) k *= 0.45f;
                        body *= 1f - 0.82f * k;
                        edge *= 1f - (file ? 0.45f + 0.15f * Mathf.Sin(now * 31f + c.rank) : 0.80f) * k;
                        hop += file ? 0.006f * k * Mathf.Sin(now * 70f + c.rank * 2f + c.col) : 0f;
                    }
                    float under = falls ? new Vector2(c.at.x - hole.x, c.at.z - hole.z).magnitude : 0f;
                    if (falls && burst < 0f && holeSize > 0.01f)
                    {
                        // Something is over it.
                        float dark = 1f - QbSmooth(under, holeSize * 0.6f, holeSize * 1.35f);
                        body *= 1f - 0.95f * dark;
                        edge *= 1f - 0.7f * dark;
                    }
                    if (burst >= 0f)
                    {
                        if (mate && c.col != 0)
                        {
                            // Split along her file: both halves heave up at the crack, and slam down again.
                            float w = burst - c.rank * T.MateRun, glow = Mathf.Exp(-Mathf.Max(0f, w) * 1.6f) * Mathf.Exp(-(Mathf.Abs(c.col) - 1f) * 0.55f);
                            if (w > 0f)
                            {
                                turn = T.MateTilt(w);
                                gap = 0.12f * Kit.EaseOut(Mathf.Clamp01(w / 0.2f));
                                body = (c.black ? new Color(0.030f, 0.022f, 0.052f) : new Color(0.62f, 0.54f, 0.40f)) + new Color(1.9f, 1.25f, 0.5f) * glow;
                                edge = new Color(1f, 0.70f, 0.30f) * 0.6f + new Color(2.6f, 1.7f, 0.6f) * glow;
                            }
                        }
                        else if (mate)
                        {
                            float glow = Mathf.Exp(-burst * 0.9f);
                            body = new Color(0.010f, 0.006f, 0.004f) + new Color(3.4f, 2.1f, 0.7f) * (0.8f * Mathf.Exp(-burst * 2.2f));
                            edge = new Color(3f, 1.6f, 0.4f) * glow;
                            hop = 0f;
                        }
                        else if (falls)
                        {
                            float r = under / T.Square;
                            if (r < 1.55f)
                            {
                                // Driven in: a dark hole, glowing round its rim.
                                float glow = Mathf.Exp(-burst * 1.5f);
                                body = new Color(0.010f, 0.006f, 0.004f) + new Color(1.6f, 0.55f, 0.08f) * (0.5f * Mathf.Exp(-burst * 4f));
                                edge = new Color(2.6f, 1.05f, 0.18f) * glow;
                                hop = 0f;
                            }
                            else
                            {
                                // All the others jump, ring after ring.
                                float w = Mathf.Exp(-Sq((r - 0.9f - burst * 10f) / 0.8f)) * Mathf.Exp(-burst * 1.1f);
                                body = body * 0.9f + new Color(1.5f, 1.0f, 0.42f) * w;
                                edge += new Color(2.4f, 1.6f, 0.6f) * w;
                                hop += 0.42f * w;
                            }
                        }
                        else if (takes)
                        {
                            float w = burst - c.rank * T.TakeRun, up = !c.black || w <= 0f ? 0f
                                : c.tall * Kit.EaseOutBack(Mathf.Clamp01(w / 0.17f)) * (1f - Smooth01((w - T.TakeStand - (T.RanksAhead - c.rank) * 0.03f) / 0.45f));
                            if (up > 0.02f)
                            {
                                float heat = 0.35f + 1.3f * Mathf.Exp(-w * 2.2f);
                                body = new Color(1.7f, 0.62f, 0.10f) * heat;
                                edge = new Color(2.6f, 1.25f, 0.28f) * heat;
                                if (leave >= 0f) up *= 1f - Smooth01(leave / 0.4f);
                                QbBlock(c, up, heat * left);
                            }
                            else if (c.black)
                            {
                                float cold = w > T.TakeStand ? 1f : 0f;
                                body = Color.Lerp(body, new Color(0.030f, 0.022f, 0.052f), cold);
                                edge = Color.Lerp(edge, new Color(1f, 0.70f, 0.30f) * 0.5f, cold);
                            }
                            else
                            {
                                // The light squares ride the shock from her end to the far one.
                                float h = Mathf.Exp(-Sq((c.rank + 0.5f - burst * 17f) / 1.1f));
                                body = body * 0.8f + new Color(1.3f, 0.85f, 0.36f) * h;
                                edge = edge * 0.8f + new Color(1.8f, 1.2f, 0.45f) * h;
                                hop += 0.12f * h;
                            }
                        }
                        else if (file && soft)
                        {
                            // It jumps, and settles.
                            float w = burst - c.rank * 0.013f, jump = w > 0f ? Mathf.Exp(-w * 5f) : 0f;
                            body = Color.Lerp(body, new Color(1.6f, 1.15f, 0.5f), jump);
                            edge += new Color(1.8f, 1.2f, 0.45f) * jump;
                            hop = w > 0f ? 0.62f * Mathf.Exp(-w * 4.5f) * Mathf.Abs(Mathf.Sin(w * 11f)) : 0f;
                        }
                        else if (file)
                        {
                            // Torn out: a dark hole, glowing round its rim.
                            float glow = Mathf.Exp(-burst * 1.7f);
                            body = new Color(0.010f, 0.006f, 0.004f) + new Color(1.6f, 0.55f, 0.08f) * (0.5f * Mathf.Exp(-burst * 4f));
                            edge = new Color(2.6f, 1.05f, 0.18f) * glow;
                            hop = 0f;
                        }
                        else
                        {
                            // The rest of the board heaves, away from it.
                            float w = Mathf.Exp(-Sq((c.off + 0.5f - burst * 9.5f) / 0.75f)) * Mathf.Exp(-burst * 1.2f);
                            body = body * 0.9f + new Color(1.5f, 1.0f, 0.42f) * w;
                            edge += new Color(2.4f, 1.6f, 0.6f) * w;
                            hop += 0.26f * w;
                        }
                    }
                    Vector3 at = c.at + c.up * (0.014f + hop), x = c.right * (half * size), z = c.ahead * (half * size);
                    if (turn > 0.01f || gap > 0.001f)
                    {
                        // About the outer edge of its half.
                        float side = Mathf.Sign(c.col), sin = Mathf.Sin(turn * Mathf.Deg2Rad), cos = Mathf.Cos(turn * Mathf.Deg2Rad), out_ = (T.MateFiles + 0.5f - Mathf.Abs(c.col)) * T.Square;
                        at += c.right * (side * (gap + out_ * (1f - cos))) + c.up * (out_ * sin);
                        x = (c.right * cos - c.up * (side * sin)) * (half * size);
                    }
                    fill.Quad(at - x - z, at - x + z, at + x + z, at + x - z, Opaque(body * left));
                    Vector3 lift = c.up * 0.004f;
                    x *= 1.02f;
                    z *= 1.02f;
                    line.Quad(at - x - z + lift, at - x + z + lift, at + x + z + lift, at + x - z + lift, Opaque(edge * left));
                }
                fill.End(1f, 0.93f * left);
                line.End();
                block?.End();
                shine?.End(1f, 0f);
            }

            /// <summary>One dark square come up out of the floor as a block of black stone, a gold line along its edges, lit from the hole it came
            /// out of.</summary>
            void QbBlock(Cell c, float up, float heat)
            {
                Vector3 y = Vector3.up * up, x = c.right * (T.Square * 0.47f), z = c.ahead * (T.Square * 0.47f), low = c.at, high = c.at + y;
                Color ember = new Color(1.05f, 0.36f, 0.05f) * heat, none = Color.black, gold = new Color(2.1f, 1.25f, 0.38f) * (0.42f + 0.4f * heat), faint = gold * 0.35f;
                Vector3 lit = Vector3.up * Mathf.Min(up, 1.25f);
                Side(-x - z, z * 2f, -c.right);
                Side(-x + z, x * 2f, c.ahead);
                Side(x + z, z * -2f, c.right);
                Side(x - z, x * -2f, -c.ahead);
                block.Quad(high - x - z, high - x + z, high + x + z, high + x - z, Color.white);
                Vector3 over = high + Vector3.up * 0.006f, ix = x * 0.92f, iz = z * 0.92f;
                shine.Quad(over - x - z, over - x + z, over - ix + iz, over - ix - iz, gold);
                shine.Quad(over + x + z, over + x - z, over + ix - iz, over + ix + iz, gold);
                shine.Quad(over - x + z, over + x + z, over + ix + iz, over - ix + iz, gold);
                shine.Quad(over + x - z, over - x - z, over - ix - iz, over + ix - iz, gold);

                void Side(Vector3 corner, Vector3 along, Vector3 face)
                {
                    Vector3 p = low + corner, off = face * 0.005f, thin = along * 0.030f;
                    block.Quad(p + along, p + along + y, p + y, p, Color.white);
                    p += off;
                    shine.Quad(p, p + along, p + along + lit, p + lit, ember, none);
                    shine.Quad(p, p + thin, p + thin + y, p + y, faint, gold);
                    shine.Quad(p + along - thin, p + along, p + along + y, p + along - thin + y, faint, gold);
                    shine.Quad(p + y - Vector3.up * 0.045f, p + along + y - Vector3.up * 0.045f, p + along + y, p + y, gold);
                }
            }

            static Color Opaque(Color c) => new Color(c.r, c.g, c.b, 1f);
            static float Sq(float x) => x * x;

            public void Destroy()
            {
                fill.Destroy();
                line.Destroy();
                block?.Destroy();
                shine?.Destroy();
            }
        }

        // ---------------------------------------------------------------- what one queen's combo keeps going

        /// <summary>The parts that last: the board, the lamps over it, the thread she leaves, the giant; and which beats of the moment under
        /// way have been.</summary>
        sealed class QbStage
        {
            readonly PawnRushSkillFx o;
            readonly QbLook a;
            public float seen, glow;
            int told;
            float next, nextB;
            public int cries, cuts;
            public QbBoard board;
            /// <summary>The blow before's, on its way out.</summary>
            public QbBoard before;
            public QbDress dress;
            /// <summary>The second blow's squares; the third's images of her.</summary>
            public QbTake take;
            public QbStar star;
            /// <summary>The fourth's shadow and what falls; the fifth's sword in the sky.</summary>
            public QbDrop drop;
            public QbSky sky;
            public readonly QbGather gather;
            public readonly QbSheet thread;
            public readonly Light[] lamps = new Light[3];
            readonly float[] lampTo = new float[3];
            float left = 1f;
            public readonly Transform giant;
            public readonly MeshRenderer giantShell, giantIn;
            readonly MaterialPropertyBlock block = new MaterialPropertyBlock();

            public QbStage(PawnRushSkillFx o, QbLook a)
            {
                this.o = o;
                this.a = a;
                o.EnsureQbShow();
                seen = o.Clock;
                thread = new QbSheet(o, o.matQbThread, "Queen's thread", 2);
                gather = new QbGather(o);
                for (int i = 0; i < lamps.Length; i++)
                {
                    var go = new GameObject("Queen's board light");
                    go.transform.SetParent(o.root, false);
                    var l = lamps[i] = go.AddComponent<Light>();
                    l.type = LightType.Point;
                    l.shadows = LightShadows.None;
                    l.intensity = 0f;
                    l.range = 5f;
                }
                giant = new GameObject("Queen of light").transform;
                giant.SetParent(o.root, false);
                giantIn = Part("Inside", o.matQbGiantIn, 0);
                giantShell = Part("Shell", o.matQbGiant, 1);
            }

            MeshRenderer Part(string name, Material m, int order)
            {
                var go = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
                go.transform.SetParent(giant, false);
                go.GetComponent<MeshFilter>().sharedMesh = QueenBladeMesh.Piece();
                var r = go.GetComponent<MeshRenderer>();
                r.sharedMaterial = m;
                r.sortingOrder = order;
                r.shadowCastingMode = ShadowCastingMode.Off;
                r.receiveShadows = false;
                r.enabled = false;
                return r;
            }

            /// <summary>The giant: where it stands, how it leans, how big; how much of it there is (0..1) and how bright.</summary>
            public void Giant(Vector3 foot, Quaternion lean, Vector3 size, float there, float bright, Color gold, Color light)
            {
                bool on = there > 0.01f && bright > 0.01f;
                giantShell.enabled = giantIn.enabled = on;
                if (!on) return;
                giant.SetPositionAndRotation(foot, lean);
                giant.localScale = size;
                block.SetColor("_Color", Hdr(Color.Lerp(gold, light, 0.15f), 0.95f * bright));
                block.SetFloat("_Dissolve", 1f - there);
                giantShell.SetPropertyBlock(block);
                block.SetColor("_Color", Hdr(gold, 0.16f * bright));
                giantIn.SetPropertyBlock(block);
            }

            /// <summary>A new moment: its beats are all to come.</summary>
            public void Turn()
            {
                told = 0;
                next = nextB = 0f;
            }

            public bool Beat(int n, bool now)
            {
                if (!now || (told & (1 << n)) != 0) return false;
                told |= 1 << n;
                return true;
            }

            /// <summary>Every <paramref name="gap"/> seconds of <paramref name="t"/>.</summary>
            public bool Every(float t, float gap) => Due(ref next, t, gap);
            public bool EveryB(float t, float gap) => Due(ref nextB, t, gap);

            static bool Due(ref float at, float t, float gap)
            {
                if (t < at) return false;
                at = Mathf.Max(at + gap, t);
                return true;
            }

            /// <summary>The board lights whoever stands on it from below: <paramref name="k"/> how much, in <paramref name="c"/>.</summary>
            public void Lamps(Color c, float k, float range = 4.6f, float rate = 14f, float high = 0.5f)
            {
                if (board == null) return;
                for (int i = 0; i < lamps.Length; i++)
                {
                    lamps[i].transform.position = board.foot + (board.star || board.falls ? Quaternion.Euler(0f, 120f * i + 60f, 0f) * board.dir * 1.9f : board.dir * (board.far * (0.08f + 0.42f * i))) + Vector3.up * high;
                    lamps[i].color = c;
                    lamps[i].range = range;
                    lampTo[i] = Mathf.Lerp(lampTo[i], k, 1f - Mathf.Exp(-rate * o.Dt));
                    lamps[i].intensity = lampTo[i] * GameSettings.FlashScale;
                }
            }

            /// <summary>A new board for the next blow; the one before goes.</summary>
            public void Lay(QbBoard next)
            {
                before?.Destroy();
                before = board;
                if (before != null && before.leaveAt < 0f) before.leaveAt = o.Clock;
                board = next;
            }

            public void Before()
            {
                if (before == null) return;
                if (o.Clock - before.leaveAt < 0.6f) before.Step(o.Clock, 1f);
                else
                {
                    before.Destroy();
                    before = null;
                }
            }

            /// <summary>All that lasts goes out. False: gone.</summary>
            public bool Fade(float d)
            {
                left -= d * 3f;
                Before();
                if (board != null)
                {
                    if (board.leaveAt < 0f && board.burstAt >= 0f) board.leaveAt = o.Clock;
                    board.Step(o.Clock, Mathf.Clamp01(left));
                }
                dress?.Fade(Mathf.Clamp01(left), d);
                take?.Hide();
                star?.Hide();
                drop?.Hide();
                sky?.Hide();
                gather.Hide();
                thread.Hide();
                Giant(default, Quaternion.identity, Vector3.one, 0f, 0f, default, default);
                foreach (var l in lamps) l.intensity *= Mathf.Exp(-9f * d);
                glow = 0f;
                return left > 0f;
            }

            /// <summary>All that belongs to the blows after the first.</summary>
            public void Clear()
            {
                take?.Destroy();
                take = null;
                star?.Destroy();
                star = null;
                drop?.Destroy();
                drop = null;
                sky?.Destroy();
                sky = null;
            }

            public void Destroy()
            {
                Clear();
                board?.Destroy();
                before?.Destroy();
                before = null;
                dress?.Destroy();
                dress = null;
                gather.Destroy();
                thread.Destroy();
                foreach (var l in lamps)
                    if (l != null) UnityEngine.Object.Destroy(l.gameObject);
                if (giant != null) UnityEngine.Object.Destroy(giant.gameObject);
            }
        }

        // ---------------------------------------------------------------- small things

        /// <summary>A thin ring of light snapping open at <paramref name="at"/>, facing the eye.</summary>
        void QbPing(Vector3 at, Color c, float size, float life = 0.24f, float bright = 2.4f)
        {
            Add(new Shape(root, "Greatsword ping", meshQuad, matRing)
            {
                life = life, at = at, billboard = true, color = c, paint = 0.45f,
                animate = (s, k) =>
                {
                    s.scale = Vector3.one * (size * Mathf.Lerp(0.25f, 1f, Kit.EaseOut(k)));
                    s.bright = bright * (1f - k) * (1f - k);
                },
            });
        }

        /// <summary>The floor broken at <paramref name="at"/>: cracks running out hot, going black, gone.</summary>
        void QbCrack(Vector3 at, float radius, float life, Color hot, float bright = 3.2f)
        {
            if (matCrack == null || hush) return;
            anims.Add(new Crack(root, meshQuad, matCrack)
            {
                at = at, radius = radius, life = life, hot = Hdr(hot, bright), paint = 0.6f,
                animate = (x, k) =>
                {
                    x.reveal = 1.05f * Kit.EaseOut(x.Age / 0.13f);
                    x.cool = Mathf.Clamp01((x.Age - 0.12f) / 0.8f);
                    x.fade = 1f - Mathf.Clamp01((k - 0.72f) / 0.28f);
                },
            });
        }

        /// <summary>A shock over the floor: a ring of bent air with a bright front, dust before it.</summary>
        void QbShock(Vector3 floor, float radius, Color front, float seconds, float strength = 1f)
        {
            if (matShockRing == null || hush) return;
            var ring = new Air(this, true, "Greatsword shock").Under();
            var f = kit.Run(seconds, (fx, d) =>
            {
                float k = Kit.EaseOut(fx.age / (seconds * 0.7f)), gone = Mathf.Clamp01((fx.age / seconds - 0.4f) / 0.6f);
                ring.Ring(floor + Vector3.up * 0.02f, Mathf.Lerp(0.2f, radius, k), Mathf.Lerp(0.2f, 0.34f * radius, k), 0.11f * strength, Kit.A(front * (1.7f * strength * (1f - 0.6f * k)), 1f), 1f - gone, 0.22f);
                return true;
            });
            f.end = ring.Destroy;
        }

        /// <summary>A beam of light standing up out of the floor (Skill Pillar): up at once, there for a breath, drawn up into the sky.</summary>
        sealed class QbPillar : Anim
        {
            static readonly int ColorId = Shader.PropertyToID("_Color"), BeatId = Shader.PropertyToID("_Beat"), GlowId = Shader.PropertyToID("_Glow"),
                SizeId = Shader.PropertyToID("_Size"), ClockId = Shader.PropertyToID("_Clock"), PoolId = Shader.PropertyToID("_Pool");
            readonly PawnRushSkillFx fx;
            readonly Transform beam, pool;
            readonly MeshRenderer beamR, poolR;
            readonly MaterialPropertyBlock block = new MaterialPropertyBlock();
            readonly Vector3 foot;
            readonly Color color;
            readonly float radius, high, hdr, delay, seed, hold, fade;
            /// <summary>The way of the row it stands in: seen from its end they stand before one another, and each gives less light.</summary>
            public Vector3 along;

            public QbPillar(PawnRushSkillFx fx, Vector3 foot, Color color, float radius, float high, float hdr, float delay, float hold, float fade)
            {
                this.fx = fx;
                this.foot = foot;
                this.color = color;
                this.radius = radius;
                this.high = high;
                this.hdr = hdr;
                this.delay = delay;
                this.hold = hold;
                this.fade = fade;
                seed = Random.value;
                beam = Part("Queen's beam", fx.swordPillarBeam, out beamR);
                pool = Part("Queen's beam pool", fx.swordPillarPool, out poolR);
            }

            Transform Part(string name, Mesh mesh, out MeshRenderer r)
            {
                var go = new GameObject(name);
                go.transform.SetParent(fx.root, false);
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                r = go.AddComponent<MeshRenderer>();
                r.sharedMaterial = fx.swordPillarMat;
                r.shadowCastingMode = ShadowCastingMode.Off;
                r.receiveShadows = false;
                r.enabled = false;
                go.transform.position = foot;
                return go.transform;
            }

            public override bool Step(float dt, Camera cam)
            {
                age += dt;
                float t = age - delay;
                if (t < 0f) return true;
                const float Rise = 0.09f;
                if (t >= Rise + hold + fade) return false;
                float tip = 1.15f * (1f - Mathf.Pow(1f - Mathf.Clamp01(t / Rise), 3f)), f = Mathf.Clamp01((t - Rise - hold) / fade);
                float end = 1f;
                if (cam != null && along != Vector3.zero)
                {
                    Vector3 look = Vector3.ProjectOnPlane(foot - cam.transform.position, Vector3.up).normalized;
                    end = Mathf.Lerp(1f, 0.42f, Sq(Vector3.Dot(look, along)));
                }
                float hdr = this.hdr * end;
                float k = (1f + 1.3f * Mathf.Exp(-t / 0.07f)) * (1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.55f, 1f, f))) * hdr * GameSettings.FlashScale;
                float low = (1f + 2f * Mathf.Exp(-t / 0.1f)) * (1f - Mathf.SmoothStep(0f, 1f, f / 0.5f)) * hdr * GameSettings.FlashScale;
                block.SetColor(ColorId, color);
                block.SetVector(BeatId, new Vector4(tip, f <= 0f ? -0.2f : -0.05f + 1.25f * f * f, 1f - 0.6f * f, k));
                block.SetVector(GlowId, new Vector4(1.4f * Mathf.Exp(-t / 0.12f), (1f + 1.6f * Mathf.Exp(-t / 0.12f)) * (1f - f), Mathf.Clamp01(t / 0.45f), low));
                block.SetVector(SizeId, new Vector4(radius, high, radius * 1.4f, seed));
                block.SetFloat(ClockId, fx.ShowClock);
                block.SetFloat(PoolId, 0f);
                beamR.SetPropertyBlock(block);
                block.SetFloat(PoolId, 1f);
                poolR.SetPropertyBlock(block);
                beamR.enabled = poolR.enabled = true;
                return true;
            }

            public override void Destroy()
            {
                if (beam != null) UnityEngine.Object.Destroy(beam.gameObject);
                if (pool != null) UnityEngine.Object.Destroy(pool.gameObject);
            }
        }

        /// <summary>A square of the board torn out of the floor and thrown up, turning over, still glowing; it breaks up as it comes down.</summary>
        void QbSlab(Vector3 floor, Vector3 v, bool black, float wide, float thick, float delay, Quaternion square)
        {
            BuildUltParts();
            if (meshCube == null || kit == null || hush) return;
            var prop = QbPart(meshCube, black ? new Color(0.16f, 0.10f, 0.09f) : new Color(0.93f, 0.86f, 0.72f), "Board slab", RealPolishMaterial(), root);
            var top = new GameObject("Slab light", typeof(MeshFilter), typeof(MeshRenderer));
            top.transform.SetParent(root, false);
            top.GetComponent<MeshFilter>().sharedMesh = meshQuad;
            var r = top.GetComponent<MeshRenderer>();
            r.sharedMaterial = matQbLine;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            r.enabled = false;
            var block = new MaterialPropertyBlock();
            Vector3 p = floor + Vector3.down * (thick * 0.5f), spin = Random.onUnitSphere;
            float turn = Random.Range(140f, 460f);
            Quaternion rot = square;
            prop.t.localScale = new Vector3(wide, thick, wide);
            prop.t.position = floor + Vector3.down * 6f;
            var f = kit.Run(delay + 1.7f, (fx, d) =>
            {
                float t = fx.age - delay;
                if (t <= 0f) return true;
                v += Vector3.down * (15f * d);
                p += v * d;
                rot = Quaternion.AngleAxis(turn * d, spin) * rot;
                bool down = v.y < 0f && p.y < floor.y + 0.1f;
                if (down)
                {
                    RealChips(floor + new Vector3(p.x - floor.x, 0.1f, p.z - floor.z), Vector3.up, black ? new Color(0.2f, 0.13f, 0.11f) : new Color(0.9f, 0.84f, 0.72f), 3, 3f, 2.2f);
                    RealPuff(new Vector3(p.x, floor.y + 0.1f, p.z), QbDust, 1, 0.4f, 0.4f, 0.4f, 0.4f, default, 1f, 0.35f);
                    return false;
                }
                prop.t.SetPositionAndRotation(p, rot);
                float glow = 3.2f * Mathf.Exp(-t * 2.4f);
                r.enabled = glow > 0.03f;
                top.transform.SetPositionAndRotation(p + rot * Vector3.up * (thick * 0.5f + 0.006f), rot * Quaternion.Euler(90f, 0f, 0f));
                top.transform.localScale = new Vector3(wide * 1.02f, wide * 1.02f, 1f);
                block.SetColor("_Color", new Color(1f, 0.62f, 0.2f) * glow);
                r.SetPropertyBlock(block);
                return true;
            });
            f.end = () =>
            {
                if (prop.t != null) UnityEngine.Object.Destroy(prop.t.gameObject);
                if (top != null) UnityEngine.Object.Destroy(top);
            };
        }

        // ---------------------------------------------------------------- the wind-up: the dark, the board, the file

        void QbOpenWindShow(QbLook a)
        {
            a.stage.Clear();
            a.stage.board?.Destroy();
            a.stage.board = new QbBoard(this, a.point, a.dir, Clock) { hidden = a.look >= T.LookCarpet, soft = a.look == T.LookSoft };
            a.stage.dress?.Destroy();
            a.stage.dress = QbDressOf(a);
            a.stage.cries = a.stage.cuts = 0;
            QbSay(1, 0.35f);
            if (a.stage.dress != null) return;
            QbSound("QbBoard", a.by, a.look == T.LookSoft ? 0.7f : 1f, a.heavy ? 0.86f : a.look == T.LookSoft ? 1.12f : 1f);
            RealFlash(a.point + Vector3.up * 0.1f, 1.4f);
            QbShock(a.point, 3.4f, QueenLightOf(a.by), 0.7f, 0.7f);
            Shake(0.12f, 0.25f);
        }

        void QbOpenWindStep(QbLook a, float t)
        {
            var s = a.stage;
            float all = Mathf.Max(0.3f, a.size), from = all * (a.heavy ? 0.34f : 0.26f), to = all * (a.heavy ? 0.74f : 0.80f);
            Color gold = QueenGoldOf(a.by), light = QueenLightOf(a.by);
            QbDarken(a, 1.42f * QbSmooth(t, 0f, 0.22f));
            float was = s.board.charge;
            s.board.charge = t < from ? -1f : (t - from) / (to - from) * (T.RanksAhead + 1.5f);
            for (int r = 0; r <= T.RanksAhead; r++)
                if (was < r && s.board.charge >= r && s.board.Has(r, 0))
                {
                    QbSoundAt("QbTick", s.board.Floor(r, 0), 0.55f + 0.05f * r, Mathf.Pow(2f, QbScale[r % QbScale.Length] / 12f));
                    MoteBurst(s.board.Floor(r, 0), 3, gold, 0.7f, 0.9f, 0.5f, 0.8f, 0.06f);
                }
            float k = QbSmooth(t, 0f, 0.4f), charged = QbAt(t, from, to);
            s.Lamps(Color.Lerp(light, gold, 0.35f + 0.5f * charged), 0.75f * k + 0.7f * charged);
            s.glow = 0.3f * k + 1.5f * charged * charged;
            if (s.Every(t, 0.045f)) MoteBurst(a.point + a.dir * Random.Range(0f, 5.5f) + s.board.right * Random.Range(-2.4f, 2.8f), 1, Color.Lerp(gold, light, 0.4f), 0.4f, 0.8f, 0.3f, 1.2f, 0.05f);
            if (t > all * 0.7f && s.EveryB(t, 0.1f)) Shake(0.03f + 0.05f * QbAt(t, all * 0.7f, all), 0.12f);
            if (!a.heavy && s.Beat(1, t >= all * 0.84f))
            {
                // A star at the point of it.
                RealFlash(a.Tip, 0.9f);
                QbSound("QbGlint", a.by, 0.8f);
            }
            if (a.heavy)
            {
                if (s.Beat(2, t >= all * 0.16f)) QbSound("QbGiantUp", a.by, 1f);
                QbGiantStep(a, t);
            }
        }

        /// <summary>Dust with the board's light in it.</summary>
        static readonly Kit.Palette QbDust = new Kit.Palette("#A88758", "#D9B982", "#4A3826", "#2A1F14");

        static readonly int[] QbScale = { 0, 2, 3, 7, 8, 12, 14, 15 };

        // ---------------------------------------------------------------- 가: she has passed

        void QbOpenGoShow(QbLook a)
        {
            Color gold = QueenGoldOf(a.by), light = QueenLightOf(a.by);
            var s = a.stage;
            if (s.board != null)
            {
                s.board.far = a.far;
                s.board.goAt = Clock;
                s.board.charge = 99f;
            }
            if (s.dress != null) { s.dress.Go(); return; }
            if (a.heavy)
            {
                QbSound("QbSlide", a.by, 1f);
                Shake(0.3f, a.size + 0.1f);
                return;
            }
            RealFlash(ChestOf(a.by), 2.2f);
            QbShock(a.point, 2.6f, light, 0.4f, 0.9f);
            RealDustRing(a.point, 4, 1.4f, 0.34f);
            QbSound("QbFlash", a.by, 1f);
            Shake(0.35f, 0.16f);
        }

        void QbOpenGoStep(QbLook a, float t)
        {
            var s = a.stage;
            Color gold = QueenGoldOf(a.by), light = QueenLightOf(a.by);
            QbDarken(a, 1.42f);
            s.glow = 3f;
            s.Lamps(light, a.heavy ? 3.6f : 2.8f, 5.5f, 30f);
            if (a.heavy)
            {
                QbGiantStep(a, t);
                Vector3 floor = FloorUnder(a.by);
                if (s.Every(t, 0.04f))
                {
                    RealPuff(floor + a.dir * 0.6f, QbDust, 2, 0.9f, 0.5f, 0.5f, 0.4f, Vector3.zero, 1f, 0.3f);
                    SparkBurst(floor + a.dir * 0.7f + Vector3.up * 0.08f, 6, gold, a.dir + Vector3.up * 0.7f, 55f, 3f, 9f, 0.45f, 0.05f);
                }
                return;
            }
            if (s.Beat(0, t > 0.02f)) QbEchoes(a);
        }

        /// <summary>Herself in light on every square she passed, as she passed it: her own shape with the sword before her, fading from where
        /// she came from.</summary>
        void QbEchoes(QbLook a)
        {
            if (a.stage.board == null || hush) return;
            // (As she will be drawn a moment later: the lunge whole.)
            Quaternion mine = Quaternion.LookRotation(a.dir), body = mine * Quaternion.Euler(0f, QbLunge[Qp.Turn], 0f) * Quaternion.Euler(QbLunge[Qp.Lean], 0f, 0f) * Quaternion.Inverse(mine);
            var mesh2 = QbShapeOf(a, body, mine * Quaternion.Euler(0f, 0f, 90f));
            if (mesh2 == null) return;
            Color gold = Color.Lerp(QueenGoldOf(a.by), QueenLightOf(a.by), 0.3f);
            int ranks = Mathf.Max(1, Mathf.RoundToInt(a.far / T.Square));
            for (int r = 0; r < ranks; r++)
            {
                float u = r / (float)ranks, life = 0.55f + 0.45f * u;
                Vector3 at = a.stage.board.Floor(r, 0);
                Add(new Shape(root, "Queen's echo", mesh2, matQbEcho)
                {
                    life = life, at = at, color = gold,
                    animate = (s, k) =>
                    {
                        s.at = at - a.dir * (0.25f * k);
                        s.bright = Mathf.Lerp(0.45f, 0.85f, u) * (1f - k) * (1f - k);
                        s.paint = 0.3f * (1f - k);
                    },
                });
            }
            kit.Run(1.3f, (fx, d) => true).end = () => { if (mesh2 != null) Destroy(mesh2); };
        }

        /// <summary>How she is drawn now, about her feet, turned by <paramref name="body"/>, and the sword in her hand that way: one mesh of light.</summary>
        Mesh QbShapeOf(QbLook a, Quaternion body, Quaternion blade)
        {
            var skin = DrawnSkinOf(a.by);
            if (skin == null || a.right == null) return null;
            var baked = new Mesh { hideFlags = HideFlags.HideAndDontSave };
            BakeSkin(skin, baked);
            Vector3 feet = QbFeetOf(a);
            Matrix4x4 m = Matrix4x4.Rotate(body) * Matrix4x4.Translate(-feet) * Matrix4x4.TRS(skin.transform.position, skin.transform.rotation, Vector3.one);
            var v = new List<Vector3>();
            var n = new List<Vector3>();
            var tri = new List<int>();
            void Take(Mesh mesh, Matrix4x4 by)
            {
                int from = v.Count;
                foreach (var p in mesh.vertices) v.Add(by.MultiplyPoint3x4(p));
                foreach (var p in mesh.normals) n.Add(by.MultiplyVector(p).normalized);
                for (int i = 0; i < mesh.subMeshCount; i++)
                    foreach (int k in mesh.GetTriangles(i)) tri.Add(from + k);
            }
            Take(baked, m);
            Take(QueenBladeMesh.Steel(), Matrix4x4.TRS(body * (a.right.Mitt - feet), blade, Vector3.one * T.Sword));
            Destroy(baked);
            if (n.Count != v.Count) return null;
            var all = new Mesh { name = "Queen's echo", hideFlags = HideFlags.HideAndDontSave, indexFormat = IndexFormat.UInt32 };
            var white = new Color[v.Count];
            for (int i = 0; i < white.Length; i++) white[i] = Color.white;
            all.SetVertices(v);
            all.SetNormals(n);
            all.SetUVs(0, new Vector2[v.Count]);
            all.colors = white;
            all.SetTriangles(tri, 0);
            all.RecalculateBounds();
            return all;
        }

        /// <summary>One of them passed. 가: a glint on him, no more. 나: bowled over.</summary>
        void QbCutShow(QbLook a, SkillFxEvent e)
        {
            if (e.target == null) return;
            Color gold = QueenGoldOf(a.by), light = QueenLightOf(a.by);
            int n = a.stage.cuts++;
            if (a.stage.dress != null) { a.stage.dress.Cut(e); return; }
            if (!a.heavy)
            {
                RealFlash(e.at, 0.7f);
                return;
            }
            RealFlash(e.at, 1.3f);
            QbPing(e.at, gold, 1.8f);
            RealChips(e.at, e.dir + Vector3.up * 0.5f, BodyColor(e.target), 8, 5f);
            RealStreak(e.target, gold, light, 0.4f, 0.3f, 0.2f, 0.6f, true);
            HitStop(2f * Frame);
            QbSoundAt("QbPin", e.at, 1f, 0.92f + 0.07f * (n % 5));
        }

        // ---------------------------------------------------------------- the silence

        void QbOpenStopShow(QbLook a)
        {
            if (a.stage.board != null) a.stage.board.stillAt = Clock;
            if (a.stage.dress != null) { a.stage.dress.Stop(); return; }
            Vector3 floor = FloorUnder(a.by);
            if (a.heavy)
            {
                // Set down: 쿵.
                QbCrack(floor, 2.2f, 2.4f, QueenGoldOf(a.by), 3f);
                QbShock(floor, 4.5f, QueenLightOf(a.by), 0.5f, 1.3f);
                RealThud(floor, 1.5f, 3, 0.34f, 16);
                HitStop(4f * Frame);
                Shake(0.6f, 0.35f);
                QbCutSound(0.05f);
                QbSoundAt("QbSet", floor, 1f, 1f, 0.02f);
                QbSoundAt("QbRing", floor, 0.8f, 1f, 0.32f);
                return;
            }
            SparkBurst(floor + Vector3.up * 0.05f, 16, QueenGoldOf(a.by), a.dir + Vector3.up * 0.25f, 24f, 3f, 9f, 0.4f, 0.045f);
            RealPuff(floor + a.dir * 0.3f, QbDust, 2, 0.7f, 0.36f, 0.45f, 0.3f, a.dir, 1f, 0.3f);
            Shake(0.16f, 0.12f);
            QbCutSound(0.09f);
            QbSoundAt("QbRing", floor, 0.8f, 1f, 0.1f);
        }

        void QbOpenStopStep(QbLook a, float t)
        {
            var s = a.stage;
            float all = Mathf.Max(0.2f, a.size);
            Color gold = QueenGoldOf(a.by), light = QueenLightOf(a.by);
            QbDarken(a, 1.5f);
            s.Lamps(Color.Lerp(light, gold, 0.3f), 1.7f, 5.5f, 11f, a.heavy ? 0.7f : 1.9f);
            s.glow = 0.5f * Mathf.Exp(-t * 3f) + 0.35f;
            if (a.heavy) QbGiantStep(a, t);
            QbThread(a, t, all);
            QbSilence(a, t, all);
        }

        /// <summary>In the silence, whatever it is clothed in: one of them begins to wonder; she taps the floor with the point.</summary>
        void QbSilence(QbLook a, float t, float all)
        {
            var s = a.stage;
            Color gold = QueenGoldOf(a.by), light = QueenLightOf(a.by);
            // One of them begins to wonder.
            if (s.Beat(3, t >= all * 0.36f))
            {
                RagdollPawn first = null;
                float best = float.MaxValue;
                var cam = ViewCamera;
                foreach (var o in RagdollPawn.All)
                {
                    if (o == null || o == a.by || o.CurrentCc != Cc4.Frozen) continue;
                    float far = cam != null ? Vector3.Distance(cam.transform.position, o.Hips.position) : 0f;
                    if (far < best) { best = far; first = o; }
                }
                if (first != null) QbCry(first, 0, a.heavy ? 1 : 0, 0f, 0f, all * 0.55f);
            }
            float tap = all * (a.heavy ? 0.76f : 0.84f);
            if (s.Beat(4, t >= tap))
            {
                if (a.heavy) QbSound("QbOrder", a.by, 1f);
                else
                {
                    Vector3 tip = a.Tip;
                    QbSoundAt("QbTok", tip, 1f);
                    QbPing(Kit.FloorUnder(tip + Vector3.up * 0.3f, 1f) + Vector3.up * 0.03f, light, 0.7f, 0.3f, 2f);
                    SparkBurst(tip, 5, gold, Vector3.up, 40f, 1f, 3f, 0.35f, 0.035f);
                }
            }
        }

        /// <summary>The line she went: a thread of light through all of them, thinner and thinner - and then it swells.</summary>
        void QbThread(QbLook a, float t, float all)
        {
            var s = a.stage;
            var cam = ViewCamera;
            if (s.board == null || cam == null) return;
            s.thread.Begin();
            float swell = QbAt(t, all - 0.09f, all), thin = Mathf.Lerp(0.16f, 0.03f, Kit.EaseOut(QbAt(t, 0f, 0.35f)));
            bool soft = a.look == T.LookSoft;
            float wide = thin + (soft ? 0.07f : 0.5f) * swell * swell, bright = 1.6f + 2.4f * Mathf.Exp(-t * 9f) + (soft ? 1.5f : 5f) * swell + 0.4f * Mathf.Sin(Clock * 43f);
            const int Parts = 8;
            Color c = Hdr(Color.Lerp(QueenGoldOf(a.by), Color.white, 0.55f), bright);
            for (int i = 0; i < Parts; i++)
            {
                float l0 = a.far * i / Parts, l1 = a.far * (i + 1) / Parts;
                Vector3 p0 = Over(l0), p1 = Over(l1), side = Vector3.Cross(p1 - p0, cam.transform.position - (p0 + p1) * 0.5f).normalized * (wide * 0.5f);
                s.thread.Quad(p0 - side, p0 + side, p1 + side, p1 - side, c);
            }
            Vector3 Over(float l)
            {
                Vector3 p = s.board.foot + s.board.dir * l;
                p.y = s.board.Floor(Mathf.RoundToInt(l / T.Square), 0).y + 0.62f;
                return p;
            }
            s.thread.End();
        }

        // ---------------------------------------------------------------- 나: a queen of light as a hand would move it

        void QbGiantStep(QbLook a, float t)
        {
            var s = a.stage;
            float all = Mathf.Max(0.1f, a.size);
            Vector3 floor = FloorUnder(a.by), right = Vector3.Cross(Vector3.up, a.dir);
            float there = 1f, bright = 1f, lift = 0f, lean = 0f, side = 0f, tall = 3.7f;
            Vector3 size = Vector3.one * tall;
            switch (a.what)
            {
                case M.OpenWind:
                {
                    float k = QbAt(t, all * 0.16f, all * 0.56f);
                    there = Mathf.Clamp01(k * 1.6f);
                    size = new Vector3(tall * Mathf.Lerp(1.25f, 1f, Kit.EaseOut(k)), tall * Mathf.Max(0.02f, Kit.EaseOutBack(k)), tall * Mathf.Lerp(1.25f, 1f, Kit.EaseOut(k)));
                    bright = 1f + 1.8f * (1f - k) + 0.12f * Mathf.Sin(t * 9f);
                    float up = QbSmooth(t, all * 0.72f, all * 0.94f);
                    lift = 0.34f * up;
                    lean = -11f * up;
                    side = 2.5f * up * Mathf.Sin(t * 8f);
                    if (k > 0f && k < 1f && s.EveryB(t, 0.02f)) MoteBurst(floor + Quaternion.Euler(0f, Random.Range(0f, 360f), 0f) * Vector3.forward * 0.8f, 2, QueenGoldOf(a.by), 0.2f, 3f, 0.4f, 0.8f, 0.07f);
                    break;
                }
                case M.OpenGo:
                {
                    float u = QbAt(t, 0f, all);
                    lift = 0.34f;
                    lean = Mathf.Lerp(-14f, 7f, u * u);
                    bright = 1.35f;
                    break;
                }
                default:
                {
                    // Down it goes; it rocks on its foot, and is gone in sparks.
                    float drop = QbAt(t, 0f, 0.05f), away = QbAt(t, 0.24f, 0.62f);
                    lift = 0.34f * (1f - drop * drop);
                    lean = 9f * Mathf.Exp(-t * 7f) * Mathf.Cos(t * 23f);
                    side = 4f * Mathf.Exp(-t * 6f) * Mathf.Sin(t * 19f);
                    there = 1f - away;
                    bright = 1.2f + 0.8f * Mathf.Exp(-t * 12f);
                    if (away > 0f && away < 1f && s.EveryB(t, 0.02f))
                        for (int i = 0; i < 5; i++)
                        {
                            float h = Random.value;
                            MoteBurst(floor + Vector3.up * (h * tall) + Quaternion.Euler(0f, Random.Range(0f, 360f), 0f) * Vector3.forward * (0.55f - 0.25f * h), 1, QueenGoldOf(a.by), 0.1f, 1.6f, 0.4f, 1.1f, 0.075f);
                        }
                    break;
                }
            }
            Quaternion turn = Quaternion.AngleAxis(lean, right) * Quaternion.AngleAxis(side, a.dir) * Quaternion.LookRotation(a.dir);
            s.Giant(floor + Vector3.up * lift, turn, size, there, bright, QueenGoldOf(a.by), QueenLightOf(a.by));
        }

        // ---------------------------------------------------------------- 쾅

        void QbOpenBurstShow(QbLook a)
        {
            var s = a.stage;
            var b = s.board;
            if (b == null) return;
            if (s.dress != null) { s.dress.Burst(); return; }
            b.burstAt = Clock;
            s.thread.Hide();
            Color gold = QueenGoldOf(a.by), light = QueenLightOf(a.by);
            float power = a.heavy ? 1.2f : 1f;
            if (a.look == T.LookSoft) { QbSoftBurst(a); return; }
            Quaternion square = Quaternion.LookRotation(a.dir);
            // It runs down the file too fast to follow, from where she stood to where she stands.
            const float Gap = 0.013f;
            bool beams = SwordPillarBuild();
            for (int r = 0; r <= T.RanksAhead; r++)
                for (int c = -1; c <= 1; c++)
                {
                    if (!b.Has(r, c)) continue;
                    Vector3 at = b.Floor(r, c);
                    bool black = ((r + c) & 1) != 0, hers = r * T.Square > a.far - 0.5f * T.Square;
                    if (hers && c == 0) continue;   // (the square she stands on holds)
                    float wait = Gap * r + Random.Range(0f, 0.012f);
                    Vector3 v = Vector3.up * Random.Range(6.2f, 10.2f) * Mathf.Sqrt(power) + b.right * (c * Random.Range(1.3f, 3f) + Random.Range(-0.7f, 0.7f)) - a.dir * Random.Range(-0.8f, 1.4f);
                    if (hers) v = v * 0.7f + b.right * (c * 1.5f);
                    QbSlab(at, v, black, T.Square * Random.Range(0.82f, 0.95f), Random.Range(0.13f, 0.2f), wait, square);
                    if (beams && (c == 0 || Random.value < 0.62f))
                        anims.Add(new QbPillar(this, at, c == 0 ? Color.Lerp(gold, light, 0.55f) : gold, c == 0 ? 0.75f : 0.5f, (c == 0 ? 8.5f : 5.5f) * Random.Range(0.8f, 1.2f) * power, c == 0 ? 1.7f : 1.15f, wait, 0.10f, Random.Range(0.45f, 0.75f)) { along = a.dir });
                }
            for (int r = 0; r <= T.RanksAhead; r++)
            {
                if (!b.Has(r, 0)) continue;
                Vector3 at = b.Floor(r, 0);
                for (int side = -1; side <= 1; side += 2)
                {
                    Vector3 rim = at + b.right * (side * 1.45f * T.Square);
                    RealPuff(rim + Vector3.up * 0.1f, QbDust, 2, 1.1f, 0.75f, 0.8f, 0.9f, b.right * side * 1.8f, 1f, 0.30f);
                    RealChips(rim, b.right * side * 0.6f + Vector3.up, FloorColor(at), 4, 8f * power, 2.6f, null, 0.5f);
                }
                SparkBurst(at + Vector3.up * 0.15f, 14, gold, Vector3.up, 30f, 5f, 17f, 0.8f, 0.06f);
                if (r % 2 == 1) QbCrack(at, 1.5f, 3f, gold, 4f);
                if (r % 3 == 0) QbShock(at, 4.6f * power, light, 0.6f, 1.1f);
            }
            Vector3 mid = b.foot + b.dir * (a.far * 0.45f);
            for (int i = 0; i < 3; i++) RealLight(b.foot + b.dir * (a.far * (0.1f + 0.38f * i)) + Vector3.up * 1.6f, 13f * power, 0.7f, 8f, light);
            RealFlash(mid + Vector3.up * 1f, 3.4f);
            HitStop(8f * Frame);
            Shake(0.95f * power, 0.9f);
            // The hard frames of the ultimates (PawnRushSkillFx.Impact.cs): all of them for her; a soft one for whoever sees it from farther off; one
            // soft frame for all with ReduceFlash.
            if (!hush) UltFrames(ImpactSeq.Blow, mid + Vector3.up * 0.8f, new UltShow { by = a.by }, null);
            QbSoundAt(a.heavy ? "QbBlastBig" : "QbBlast", mid, 1f);
        }

        /// <summary>A: the same thing with less force: the squares jump and settle, a few thin beams, some flat pieces of light.</summary>
        void QbSoftBurst(QbLook a)
        {
            var b = a.stage.board;
            Color gold = QueenGoldOf(a.by), light = QueenLightOf(a.by);
            Quaternion square = Quaternion.LookRotation(a.dir);
            bool beams = SwordPillarBuild();
            for (int r = 0; r <= T.RanksAhead; r++)
            {
                if (!b.Has(r, 0)) continue;
                Vector3 at = b.Floor(r, 0);
                bool hers = r * T.Square > a.far - 0.5f * T.Square;
                float wait = 0.013f * r;
                if (!hers)
                {
                    int c = (r & 1) == 0 ? -1 : 1;
                    if (b.Has(r, c)) QbSlab(b.Floor(r, c), Vector3.up * Random.Range(5f, 7.5f) + b.right * (c * Random.Range(1.5f, 3f)), true, T.Square * 0.72f, 0.09f, wait, square);
                    if (beams) anims.Add(new QbPillar(this, at, Color.Lerp(gold, light, 0.4f), 0.55f, Random.Range(2.6f, 3.6f), 0.95f, wait, 0.05f, 0.32f) { along = a.dir });
                }
                SparkBurst(at + Vector3.up * 0.15f, 12, gold, Vector3.up, 38f, 4f, 12f, 0.7f, 0.055f);
                MoteBurst(at + Vector3.up * 0.3f, 3, gold, 1.1f, 1.6f, 1.2f, 1.2f, 0.07f);
                if (r % 3 == 1) QbShock(at, 3f, light, 0.45f, 0.7f);
            }
            Vector3 mid = b.foot + b.dir * (a.far * 0.45f);
            RealLight(mid + Vector3.up * 1.5f, 6f, 0.4f, 7f, light);
            RealFlash(mid + Vector3.up * 0.8f, 1.8f);
            HitStop(4f * Frame);
            Shake(0.5f, 0.45f);
            QbSoundAt("QbBlastSoft", mid, 1f);
        }

        void QbOpenBurstStep(QbLook a, float t)
        {
            var s = a.stage;
            Color gold = QueenGoldOf(a.by), light = QueenLightOf(a.by);
            s.thread.Hide();
            s.Giant(default, Quaternion.identity, Vector3.one, 0f, 0f, default, default);
            // (One that hit somebody opens the next: the dark and the board stay for it.)
            bool goes = s.cries > 0 && a.by.QueenBladeStep > 0;
            QbDarken(a, Mathf.Max(goes ? 0.85f : 0f, 1.42f * (1f - QbSmooth(t, 0.55f, 1.05f))));
            s.Lamps(Color.Lerp(light, gold, 0.6f), 7f * Mathf.Exp(-t * 2.6f), 6.5f, 40f, 0.9f);
            s.glow = 0.9f * Mathf.Exp(-t * 2f);
            if (!goes && s.board != null && s.board.leaveAt < 0f && t > 0.72f) s.board.leaveAt = Clock;
            // Embers over the hole.
            if (t < 0.9f && s.Every(t, 0.03f) && s.board != null)
                MoteBurst(s.board.foot + s.board.dir * Random.Range(0f, a.far) + s.board.right * Random.Range(-1.2f, 1.2f) + Vector3.up * 0.1f, 2, new Color(1f, 0.55f, 0.16f), 0.3f, 1.8f, 0.8f, 1.1f, 0.06f);
        }

        /// <summary>One thrown up out of it: a streak after him, and what he has to say.</summary>
        void QbHitShow(QbLook a, SkillFxEvent e)
        {
            if (e.target == null) return;
            Color gold = QueenGoldOf(a.by), light = QueenLightOf(a.by);
            a.stage.dress?.Hit(e);
            if (a.look == T.LookDark) RealStreak(e.target, gold, light, 0.75f, 0.34f, 0.24f, 0.75f, true);
            else if (a.look == T.LookSoft || a.look == T.LookArrow) RealStreak(e.target, gold, light, 0.6f, 0.17f, 0.22f, 0.42f, true);
            RealChips(e.at, Vector3.up, BodyColor(e.target), 10, 5.5f);
            QbCry(e.target, 1, a.stage.cries++, 0.28f + 0.22f * a.stage.cries, 0.18f);
        }

        // ---------------------------------------------------------------- the dark

        float qbNight, qbNightAsked;

        /// <summary>How dark she makes this screen's world this frame (UltScreenIdle dims the lights by it; over 1: more than an ultimate does).
        /// Asked for each frame by QbDarken.</summary>
        float QbNightNow(float dt)
        {
            QcReady();
            qbNight = Mathf.MoveTowards(qbNight, qbNightAsked, dt * (qbNightAsked > qbNight ? 6.5f : 3f));
            qbNightAsked = 0f;
            return qbNight;
        }

        /// <summary>...all of it on her own screen and close by, none from 30 m on.</summary>
        void QbDarken(QbLook a, float k)
        {
            var cam = ViewCamera;
            float near = cam == null ? 0f : Viewer != null && Viewer == a.by ? 1f : 1f - Mathf.Clamp01((Vector3.Distance(cam.transform.position, a.point) - 14f) / 16f);
            if (a.look == T.LookSoft) k *= 0.28f;
            qbNightAsked = Mathf.Max(qbNightAsked, k * near);
        }

        // ---------------------------------------------------------------- each frame

        /// <summary>She gathers strength, and all can see it; one of them says what is to be done about it.</summary>
        void QbGathers(QbLook a, float t, float d)
        {
            var s = a.stage;
            bool on = a.what == M.OpenWind;
            float all = Mathf.Max(0.3f, a.size), k = on ? QbAt(t, all * 0.12f, all * 0.92f) : 0f;
            if (on && t > all * 0.97f) k = 0f;
            Color c = Color.Lerp(QueenGoldOf(a.by), QueenLightOf(a.by), 0.25f);
            // (The carpet and the petals are sign enough by themselves.)
            if (a.look == T.LookCarpet || a.look == T.LookPetals) k = 0f;
            s.gather.Step(a.grip + a.Along * (0.35f * a.drawn), k, c, Clock, d, ViewCamera);
            if (!on || !s.Beat(12, t >= all * 0.40f)) return;
            RagdollPawn near = null;
            float best = 9f;
            foreach (var o in RagdollPawn.All)
            {
                if (o == null || o == a.by || OnSide(a.by, o) || o.State != PawnState.Active) continue;
                float far = Vector3.Distance(o.Hips.position, a.by.Hips.position);
                if (far < best) { best = far; near = o; }
            }
            if (near != null) QbCry(near, 2, a.look, 0f, 0f, 1.1f);
        }

        void QbShow(QbLook a, float t, float d)
        {
            var s = a.stage;
            if (s.sky != null)
            {
                QbMateStep(a, t, d);
                return;
            }
            if (s.drop != null)
            {
                QbFallStep(a, t, d);
                return;
            }
            if (s.star != null)
            {
                QbStarStep(a, t, d);
                return;
            }
            if (s.take != null)
            {
                QbTakeStep(a, t, d);
                return;
            }
            if (s.board == null) return;
            QbGathers(a, t, d);
            if (s.dress != null)
            {
                float all = Mathf.Max(0.1f, a.size);
                switch (a.what)
                {
                    case M.OpenWind: s.dress.Wind(t, all, d); break;
                    case M.OpenGo: s.glow = 2.6f; s.dress.GoStep(t, all, d); break;
                    case M.OpenStop: s.glow = 0.4f; QbSilence(a, t, all); s.dress.StopStep(t, all, d); break;
                    case M.OpenBurst: s.glow = 0.7f * Mathf.Exp(-t * 2f); s.dress.BurstStep(t, d); break;
                    case QbLost: s.glow = 0f; if (s.Beat(20, true)) s.dress.Lose(); s.dress.LoseStep(t, d); break;
                }
                return;
            }
            switch (a.what)
            {
                case M.OpenWind: QbOpenWindStep(a, t); break;
                case M.OpenGo: QbOpenGoStep(a, t); break;
                case M.OpenStop: QbOpenStopStep(a, t); break;
                case M.OpenBurst: QbOpenBurstStep(a, t); break;
                case QbLost:
                    // Knocked over: the light goes out, square by square, back to where she stood.
                    if (s.board.leaveAt < 0f) s.board.leaveAt = Clock;
                    s.board.charge = -1f;
                    s.thread.Hide();
                    s.Giant(default, Quaternion.identity, Vector3.one, 0f, 0f, default, default);
                    s.Lamps(QueenLightOf(a.by), 0f);
                    s.glow = 0f;
                    break;
            }
            s.board.Step(Clock, 1f);
        }

        // ---------------------------------------------------------------- sounds

        /// <summary>One layer of a sound: a clip (its path under Resources), how loud, how high.</summary>
        readonly struct QbVoice
        {
            public readonly string path;
            public readonly float level, pitch;
            public QbVoice(string path, float level, float pitch = 1f) { this.path = path; this.level = level; this.pitch = pitch; }
        }

        /// <summary>Her own (QueenBladeSfx, made by code: Tools not kept) over clips the game already has.</summary>
        static readonly Dictionary<string, QbVoice[]> QbVoices = new Dictionary<string, QbVoice[]>
        {
            { "QbBoard", new[] { new QbVoice("QueenBladeSfx/QbBoard", 1f) } },
            { "QbTick", new[] { new QbVoice("QueenBladeSfx/QbTick", 0.7f) } },
            { "QbGlint", new[] { new QbVoice("QueenBladeSfx/QbTick", 0.8f, 2.4f), new QbVoice("Loading/SwordPick/Sound/SwordOpen", 0.35f, 1.3f) } },
            { "QbFlash", new[] { new QbVoice("QueenBladeSfx/QbFlash", 1f), new QbVoice("PawnRushHallSfx/HallHammerWhoosh", 0.6f, 1.5f) } },
            { "QbRing", new[] { new QbVoice("QueenBladeSfx/QbRing", 0.5f, 1.02f) } },
            { "QbTok", new[] { new QbVoice("QueenBladeSfx/QbTok", 1f) } },
            { "QbOrder", new[] { new QbVoice("PawnRushHallSfx/HallHammerWhoosh", 0.7f, 1.35f), new QbVoice("QueenBladeSfx/QbTok", 0.8f, 0.7f) } },
            { "QbGiantUp", new[] { new QbVoice("QueenBladeSfx/QbGiantUp", 1f) } },
            { "QbSlide", new[] { new QbVoice("QueenBladeSfx/QbSlide", 1f) } },
            { "QbSet", new[] { new QbVoice("QueenBladeSfx/QbSet", 1f), new QbVoice("SwordFightSkillSfx/RookSlam", 0.6f, 0.7f) } },
            { "QbPin", new[] { new QbVoice("RoyalClockTowerSfx/CtDrumStep0", 0.8f, 1.1f), new QbVoice("QueenBladeSfx/QbTok", 0.9f, 0.8f) } },
            { "QbBlast", new[] { new QbVoice("QueenBladeSfx/QbBlast", 1f), new QbVoice("PawnRushSkillRealSfx/RkCrash", 0.8f, 0.75f), new QbVoice("RoyalObservatorySfx/RoMeteorImpact", 0.6f, 0.85f) } },
            { "QbBlastBig", new[] { new QbVoice("QueenBladeSfx/QbBlast", 1f, 0.84f), new QbVoice("SwordFightSkillSfx/RookCollapse", 0.8f, 0.75f), new QbVoice("PawnRushSkillRealSfx/RkCrash", 0.8f, 0.62f), new QbVoice("RoyalObservatorySfx/RoMeteorImpact", 0.7f, 0.7f) } },
            { "QbBlastSoft", new[] { new QbVoice("QueenBladeSfx/QbBlast", 0.55f, 1.25f), new QbVoice("QueenBladeSfx/QbTick", 0.6f, 1.5f) } },
            { "QbFanfare", new[] { new QbVoice("QueenBladeSfx/QbFanfare", 0.8f) } },
            { "QbCarpetOut", new[] { new QbVoice("QueenBladeSfx/QbCarpetOut", 0.9f) } },
            { "QbCarpetShake", new[] { new QbVoice("QueenBladeSfx/QbCarpetShake", 1f) } },
            { "QbPopper", new[] { new QbVoice("QueenBladeSfx/QbPopper", 0.9f) } },
            { "QbDraw", new[] { new QbVoice("QueenBladeSfx/QbDraw", 0.8f) } },
            { "QbTwang", new[] { new QbVoice("QueenBladeSfx/QbTwang", 1f), new QbVoice("QueenBladeSfx/QbPopper", 0.45f, 0.7f) } },
            { "QbPetals", new[] { new QbVoice("QueenBladeSfx/QbPetals", 0.9f) } },
            { "QbGust", new[] { new QbVoice("QueenBladeSfx/QbGust", 1f) } },
            { "QbLift", new[] { new QbVoice("QueenBladeSfx/QbLift", 0.9f) } },
            { "QbStab", new[] { new QbVoice("QueenBladeSfx/QbStab", 1f) } },
            { "QbStones", new[] { new QbVoice("QueenBladeSfx/QbStones", 1f) } },
            { "QbSink", new[] { new QbVoice("QueenBladeSfx/QbSink", 0.9f) } },
            { "QbDrop", new[] { new QbVoice("QueenBladeSfx/QbDrop", 0.8f) } },
            { "QbImage", new[] { new QbVoice("QueenBladeSfx/QbTick", 0.8f), new QbVoice("QueenBladeSfx/QbImage", 0.8f) } },
            { "QbEight", new[] { new QbVoice("QueenBladeSfx/QbFlash", 1f, 0.8f), new QbVoice("QueenBladeSfx/QbFlash", 0.7f, 1.25f), new QbVoice("PawnRushHallSfx/HallHammerWhoosh", 0.8f, 1.1f) } },
            { "QbStarOff", new[] { new QbVoice("QueenBladeSfx/QbStarOff", 1f), new QbVoice("SwordFightSkillSfx/RookCollapse", 0.6f, 0.8f), new QbVoice("RoyalObservatorySfx/RoMeteorImpact", 0.7f, 0.8f) } },
            { "QbUp", new[] { new QbVoice("QueenBladeSfx/QbUp", 1f), new QbVoice("QueenBladeSfx/QbFlash", 0.7f, 0.9f) } },
            { "QbWhistle", new[] { new QbVoice("QueenBladeSfx/QbWhistle", 0.8f) } },
            { "QbCrash", new[] { new QbVoice("QueenBladeSfx/QbCrash", 1f), new QbVoice("SwordFightSkillSfx/RookSlam", 0.8f, 0.6f), new QbVoice("RoyalObservatorySfx/RoMeteorImpact", 0.8f, 0.7f) } },
            { "QbSky", new[] { new QbVoice("QueenBladeSfx/QbSky", 1f) } },
            { "QbLean", new[] { new QbVoice("QueenBladeSfx/QbLean", 1f) } },
            { "QbSlap", new[] { new QbVoice("QueenBladeSfx/QbSlap", 1f), new QbVoice("PawnRushSkillRealSfx/RkCrash", 0.7f, 0.7f) } },
            { "QbSplit", new[] { new QbVoice("QueenBladeSfx/QbSplit", 1f), new QbVoice("SwordFightSkillSfx/RookCollapse", 0.8f, 0.65f), new QbVoice("RoyalObservatorySfx/RoMeteorImpact", 0.8f, 0.6f) } },
            { "QbOut", new[] { new QbVoice("SwordFightUltSfx/QueenUltRise", 0.7f, 0.6f) } },
            { "QbClang", new[] { new QbVoice("Loading/SwordPick/Sound/SwordClash", 0.7f, 0.8f), new QbVoice("RoyalWardrobeSfx/RwIronHit", 0.7f, 1.1f) } },
            // The five blows of QueenMoves.cs, as they sounded in the film of 12-31 11:05; the crown and the last one's drum: 14:06.
            { "QcFall", new[] { new QbVoice("PawnRushHallSfx/HallHammerWhoosh", 0.55f, 1.15f) } },
            { "QcLand", new[] { new QbVoice("PawnRushSkillRealSfx/RkCrash", 0.6f), new QbVoice("Loading/SwordPick/Sound/SwordClash", 0.55f, 0.62f), new QbVoice("SwordFightSkillSfx/RookSlam", 0.45f, 0.9f) } },
            { "QcOut", new[] { new QbVoice("Loading/SwordPick/Sound/SwordOpen", 0.75f, 0.85f), new QbVoice("QueenBladeSfx/QbDraw", 0.35f) } },
            { "QcTip", new[] { new QbVoice("PawnRushSkillRealSfx/KnStomp", 0.35f, 1.1f), new QbVoice("Loading/SwordPick/Sound/SwordClash", 0.18f, 0.8f) } },
            { "QcHeft", new[] { new QbVoice("PawnRushHallSfx/HallHammerWhoosh", 0.45f, 0.75f) } },
            { "QcPoint", new[] { new QbVoice("Loading/SwordPick/Sound/SwordClash", 0.22f, 1.2f) } },
            { "QcDash", new[] { new QbVoice("PawnRushHallSfx/HallHammerWhoosh", 0.95f, 0.85f), new QbVoice("SwordFightUltSfx/QueenUltRise", 0.35f, 1.2f) } },
            { "QcRam", new[] { new QbVoice("RoyalWardrobeSfx/RwIronHit", 0.75f, 0.8f), new QbVoice("PawnRushSkillRealSfx/RkCrash", 0.75f, 1.05f), new QbVoice("PawnRushSkillRealSfx/FeelHit", 0.7f) } },
            { "QcBrake", new[] { new QbVoice("QueenBladeSfx/QbStab", 0.7f, 0.9f), new QbVoice("SwordFightSkillSfx/RookSlam", 0.4f, 0.9f) } },
            { "QcFlop", new[] { new QbVoice("PawnRushSkillRealSfx/FeelHit", 0.45f, 0.9f) } },
            { "QcTurn", new[] { new QbVoice("SwordFightSkillSfx/SwingRook", 0.5f) } },
            { "QcStrain", new[] { new QbVoice("RoyalWardrobeSfx/RwTrunkCreak", 0.8f, 0.75f) } },
            { "QcHeave", new[] { new QbVoice("PawnRushSkillRealSfx/RkCrash", 1f, 0.7f), new QbVoice("SwordFightSkillSfx/RookSlam", 0.9f, 0.66f), new QbVoice("RoyalObservatorySfx/RoMeteorImpact", 0.75f, 0.8f), new QbVoice("PawnRushHallSfx/HallHammerWhoosh", 0.9f, 0.7f) } },
            { "QcToss", new[] { new QbVoice("PawnRushHallSfx/HallHammerWhoosh", 0.6f, 1.35f) } },
            { "QcFlat", new[] { new QbVoice("SwordFightSkillSfx/RookSlam", 0.8f, 0.8f), new QbVoice("PawnRushSkillRealSfx/KnStomp", 0.6f, 0.8f) } },
            { "QcHeft2", new[] { new QbVoice("RoyalWardrobeSfx/RwTrunkCreak", 0.55f, 0.95f), new QbVoice("PawnRushSkillRealSfx/KnStomp", 0.4f, 0.7f) } },
            { "QcCrownRise", new[] { new QbVoice("RoyalWardrobeSfx/RwCrownRise", 0.9f, 0.85f), new QbVoice("QueenBladeSfx/QbSky", 0.5f) } },
            { "QcLeaf", new[] { new QbVoice("QueenBladeSfx/QbTick", 0.55f) } },
            { "QcHaul", new[] { new QbVoice("PawnRushMiniGameSfx/sfx_rope_creak", 0.7f, 0.7f), new QbVoice("RoyalWardrobeSfx/RwTrunkCreak", 0.5f, 0.6f) } },
            { "QcCrownDrop", new[] { new QbVoice("PawnRushHallSfx/HallHammerWhoosh", 1f, 0.6f) } },
            { "QcCrownLand", new[] { new QbVoice("PawnRushSkillRealSfx/RkCrash", 1f, 0.56f), new QbVoice("RoyalWardrobeSfx/RwCrownLand", 1f, 0.6f), new QbVoice("RoyalWardrobeSfx/RwIronHit", 0.8f, 0.45f), new QbVoice("RoyalObservatorySfx/RoMeteorImpact", 0.9f, 0.62f) } },
            { "QcRattle", new[] { new QbVoice("RoyalWardrobeSfx/RwIronHit", 0.5f, 0.75f), new QbVoice("SwordFightSkillSfx/RookSlam", 0.3f, 1f) } },
            { "QcDrum", new[] { new QbVoice("PawnRushSkillRealSfx/KnStomp", 0.9f, 0.62f), new QbVoice("SwordFightSkillSfx/RookSlam", 0.55f, 0.55f) } },
            { "QcPetals", new[] { new QbVoice("PawnRushSkillRealSfx/RkCrash", 0.8f, 0.7f), new QbVoice("RoyalWardrobeSfx/RwIronHit", 0.6f, 0.55f), new QbVoice("SwordFightSkillSfx/RookSlam", 0.8f, 0.6f) } },
            { "QcWings", new[] { new QbVoice("RoyalWardrobeSfx/RwTrunkCreak", 0.6f, 0.95f) } },
            { "QcClap", new[] { new QbVoice("QueenBladeSfx/QbSlap", 1f, 0.8f), new QbVoice("PawnRushSkillRealSfx/RkCrash", 0.95f, 0.88f), new QbVoice("SwordFightSkillSfx/RookSlam", 0.85f, 0.8f) } },
            { "QcOpen", new[] { new QbVoice("RoyalWardrobeSfx/RwTrunkCreak", 0.35f, 1.1f) } },
            { "QcLeap", new[] { new QbVoice("PawnRushHallSfx/HallHammerWhoosh", 0.8f, 1.05f) } },
            { "QcCatch", new[] { new QbVoice("QueenBladeSfx/QbDraw", 0.5f, 1.1f), new QbVoice("Loading/SwordPick/Sound/SwordClash", 0.35f, 1.2f) } },
            { "QcDive", new[] { new QbVoice("PawnRushHallSfx/HallHammerWhoosh", 0.6f, 1.3f) } },
            { "QcPlant", new[] { new QbVoice("Loading/SwordPick/Sound/SwordClash", 0.6f, 0.62f), new QbVoice("SwordFightSkillSfx/RookSlam", 0.6f, 0.9f) } },
            { "QcBurst", new[] { new QbVoice("QueenBladeSfx/QbBlast", 0.95f), new QbVoice("PawnRushSkillRealSfx/RkCrash", 1f, 0.64f), new QbVoice("RoyalObservatorySfx/RoMeteorImpact", 0.95f, 0.72f), new QbVoice("SwordFightSkillSfx/RookSlam", 0.8f, 0.65f) } },
        };

        readonly Dictionary<string, AudioClip> qbClips = new Dictionary<string, AudioClip>();

        AudioClip QbClip(string path)
        {
            if (!qbClips.TryGetValue(path, out var c)) qbClips[path] = c = Resources.Load<AudioClip>(path);
            return c;
        }

        void QbPlay(string path, float level, float pitch, float delay)
        {
            if (hush || root == null || level <= 0.01f) return;
            UltAudioBuild();
            UltPlay(QbClip(path), level, delay, pitch);
        }

        void QbSound(string name, RagdollPawn by, float level, float pitch = 1f, float delay = 0f) => QbSoundAt(name, by != null ? ChestOf(by) : Vector3.zero, level, pitch, delay);

        void QbSoundAt(string name, Vector3 at, float level, float pitch = 1f, float delay = 0f)
        {
            if (!QbVoices.TryGetValue(name, out var layers)) return;
            float heard = level * S3Heard(at), sway = name == "QbTick" ? 1f : Random.Range(0.985f, 1.015f);
            foreach (var v in layers) QbPlay(v.path, v.level * heard, v.pitch * pitch * sway, delay);
        }

        /// <summary>Every sound of the skills that is on now is gone in <paramref name="seconds"/>: the breath is held.</summary>
        void QbCutSound(float seconds)
        {
            if (hush || root == null || kit == null) return;
            var on = new List<(AudioSource s, float v)>();
            foreach (var s in root.GetComponents<AudioSource>())
                if (s != null && s.isPlaying && s != ultLoop) on.Add((s, s.volume));
            kit.Run(seconds, (fx, d) =>
            {
                foreach (var (s, v) in on)
                    if (s != null) s.volume = v * (1f - Mathf.Clamp01(fx.age / seconds));
                return true;
            }).end = () =>
            {
                foreach (var (s, v) in on)
                {
                    if (s == null) continue;
                    s.Stop();
                    s.volume = v;
                }
            };
        }

        /// <summary>The step's name, in English, over the whole arena: everyone hears it alike, wherever they are (dy: "스킬명을 글로벌 음성으로 …
        /// 멋있게. 막 perpetual check checkmate").</summary>
        void QbSay(int step, float delay = 0f) => QbPlay("QueenBladeSfx/QbName" + Mathf.Clamp(step, 1, 5), 1f, 1f, delay);

        // ---------------------------------------------------------------- what the struck ones say

        static readonly string[][] QbCries =
        {
            new[] { "...어?", "...응?" },
            new[] { "으아아악~!", "언제에에~?!", "나 왜 날아~!", "엄마야~!", "바닥이 없어~!" },
            new[] { "저거 막아~!", "빨리 밀어~!" },
            new[] { "…뭐지?", "…응?" },
            new[] { "떠, 떴다~?!", "내려줘~!", "발이 안 닿아~!", "둥실~?", "멀미 나~!" },
            new[] { "퀸이 몇 명이야?!", "사방이 퀸이야~!", "어디로 도망가?!" },
            new[] { "…어두워졌는데?", "위, 위에~?!", "피해애~!" },
            new[] { "저, 저게 뭐야…?", "너무 크잖아~!!" },
            new[] { "졌습니다…", "무르기 없나요~?", "항복…", "한 판만 더…", "잘 뒀는데…" },
        };

        float qbCriedAt = -9f;

        /// <summary>One of them says something (a speech bubble), never two in the same breath. The same words on every screen.</summary>
        void QbCry(RagdollPawn who, int set, int n, float delay = 0.12f, float gap = 0.4f, float life = 1.15f)
        {
            if (who == null || kit == null || hush || NoWords || Mathf.Abs(Clock + delay - qbCriedAt) < gap) return;
            qbCriedAt = Clock + delay;
            var words = QbCries[Mathf.Clamp(set, 0, QbCries.Length - 1)];
            string word = Loc.T(words[Mathf.Abs(n) % words.Length]);
            kit.Run(Mathf.Max(0.01f, delay), (fx, d) => true).end = () =>
            {
                if (who != null && kit != null) SayBubble(who, word, life, 0.22f);
            };
        }
    }
}
