using System.Collections.Generic;
using UnityEngine;
using Random = UnityEngine.Random;

namespace ChessFight.RagdollLab
{
    /// <summary>
    /// R1033, R1029, R1038 (2027-01-01): what the bishop's, the rook's and the knight's broken boards are put together from, over
    /// what the king's already had (PawnRushSkillFx.UltBreak.cs): a hole of ink, a strip of shadow, a groove torn along the way
    /// something was dragged, boards heaved up along a split, squares' edges kept red-hot. Sword Fight only.
    /// </summary>
    public partial class PawnRushSkillFx
    {
        /// <summary>Out fast, then settling (0..1).</summary>
        static float BreakEase(float x) { x = 1f - Mathf.Clamp01(x); return 1f - x * x * x; }

        // ---------------------------------------------------------------- a hole of ink

        /// <summary>The board's own rectangle for the shaders that must not paint past it.</summary>
        static Vector4 BreakRoomOf(BreakBoard b) => b == null || b.arena == null ? new Vector4(-10000f, -10000f, 10000f, 10000f)
            : new Vector4(b.mid.x - b.half, b.mid.z - b.half, b.mid.x + b.half, b.mid.z + b.half);

        BreakPart BreakPoolMake(string name, BreakInk ink, BreakBoard b)
        {
            var p = BreakMake(name, meshBreakFlat, matBreakPool, ink);
            p.block.SetVector(BreakRoomId, BreakRoomOf(b));
            p.block.SetFloat(BreakSeedId, Random.Range(0f, 40f));
            p.block.SetFloat(BreakTopId, 2.2f);
            return p;
        }

        /// <summary>A hole laid at <paramref name="at"/>: its lip <paramref name="r"/> m out once <paramref name="fill"/> is 1.</summary>
        void BreakPoolLay(BreakPart p, Vector3 at, float r, float fill, float alpha, float light = 1f)
        {
            if (p == null || p.tf == null) return;
            bool on = fill > 0.01f && alpha > 0.01f && r > 0.02f;
            p.Show(on);
            if (!on) return;
            float half = r / 0.78f;
            p.tf.SetPositionAndRotation(at, Quaternion.identity);
            p.tf.localScale = new Vector3(half * 2f, 1f, half * 2f);
            BreakPaint(p, light);
            p.block.SetFloat(BreakFillId, fill);
            p.block.SetFloat(BreakAlphaId, alpha);
            p.block.SetFloat(BreakClockId, RealClock % 600f);
            p.Apply();
        }

        // ---------------------------------------------------------------- a strip of shadow, of thread, of smoke

        /// <summary>A strip along its points turned to the eye, drawn with the skills' own strip of shadow (SHADE_RIBBON): thin it is
        /// a thread, wide it is smoke.</summary>
        sealed class BreakRibbon
        {
            public const int Points = 20;
            public readonly Vector3[] p = new Vector3[Points];
            public BreakPart part;
            public float seed = Random.value;
            Mesh mesh;
            readonly Vector3[] v = new Vector3[Points * 2];

            public BreakRibbon(PawnRushSkillFx fx, BreakInk ink, string name, Material mat)
            {
                mesh = new Mesh { name = "Ult break " + name, hideFlags = HideFlags.HideAndDontSave };
                mesh.MarkDynamic();
                var uv = new Vector2[Points * 2];
                var t = new int[(Points - 1) * 6];
                for (int i = 0; i < Points; i++)
                {
                    uv[i * 2] = new Vector2(i / (Points - 1f), -1f);
                    uv[i * 2 + 1] = new Vector2(i / (Points - 1f), 1f);
                    if (i == Points - 1) break;
                    int k = i * 6, a = i * 2;
                    t[k] = a; t[k + 1] = a + 1; t[k + 2] = a + 2; t[k + 3] = a + 2; t[k + 4] = a + 1; t[k + 5] = a + 3;
                }
                mesh.vertices = v; mesh.uv = uv; mesh.triangles = t;
                part = fx.BreakMake(name, mesh, mat, ink);
                part.block.SetFloat(BreakSeedId, seed * 40f);
                part.block.SetFloat(BreakTopId, 2.4f);
            }

            /// <summary>Its points have moved: <paramref name="wide"/> m to either side at its middle, <paramref name="tail"/> of that
            /// at its first point, <paramref name="head"/> at its last.</summary>
            public void Lay(PawnRushSkillFx fx, float wide, Vector3 eye, float alpha, float back, float light = 1f, float tail = 0.45f, float head = 0.45f)
            {
                if (part == null || part.tf == null) return;
                part.Show(alpha > 0.005f);
                if (alpha <= 0.005f) return;
                part.tf.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
                for (int i = 0; i < Points; i++)
                {
                    Vector3 way = p[Mathf.Min(i + 1, Points - 1)] - p[Mathf.Max(i - 1, 0)], across = Vector3.Cross(way, eye - p[i]);
                    across = across.sqrMagnitude > 1e-8f ? across.normalized : Vector3.right;
                    float f = i / (Points - 1f), w = wide * Mathf.Lerp(Mathf.Lerp(tail, head, f), 1f, Mathf.Sin(Mathf.PI * f));
                    v[i * 2] = p[i] - across * w;
                    v[i * 2 + 1] = p[i] + across * w;
                }
                mesh.vertices = v;
                mesh.RecalculateBounds();
                fx.BreakPaint(part, light);
                part.block.SetFloat(BreakAlphaId, Mathf.Clamp01(alpha));
                part.block.SetFloat(BreakBackId, back);
                part.block.SetFloat(BreakClockId, fx.RealClock % 600f);
                part.Apply();
            }

            public void Free()
            {
                part?.Free();
                part = null;
                if (mesh != null) Object.Destroy(mesh);
                mesh = null;
            }
        }

        // ---------------------------------------------------------------- a groove

        /// <summary>A groove torn into the board along the way something went: hot where it is fresh, closing <see cref="life"/> s after
        /// it was cut. It goes on by itself once what cut it is gone.</summary>
        sealed class BreakTrail
        {
            /// <summary>x, z, how far along it (m; below 0: lifted there), when.</summary>
            public readonly List<Vector4> line = new List<Vector4>();
            public Mesh mesh;
            public BreakPart part;
            public float y, longs, half = 0.055f, life = 3.4f, heat = 0.75f, cool = 0.45f;
            /// <summary>It never cools below this while it is open (the queen's gashes, R1030).</summary>
            public float keep;
            public bool done;
        }

        BreakTrail BreakTrailMake(BreakInk ink, float y, float half, float life, float heat, float cool)
        {
            var t = new BreakTrail { y = y, half = half, life = life, heat = heat, cool = cool };
            t.mesh = new Mesh { name = "Ult break trail", hideFlags = HideFlags.HideAndDontSave };
            t.mesh.MarkDynamic();
            t.part = BreakMake("trail", t.mesh, matBreakGroove, ink);
            anims.Add(new Ongoing((age, dt) =>
            {
                BreakTrailDraw(t);
                return !t.done || t.line.Count > 0;
            }, () =>
            {
                t.part.Free();
                if (t.mesh != null) Object.Destroy(t.mesh);
                t.mesh = null;
            }));
            return t;
        }

        /// <summary>It goes on to <paramref name="p"/>; true when that was far enough to be cut.</summary>
        bool BreakTrailTo(BreakTrail t, Vector3 p, float step = 0.06f)
        {
            var line = t.line;
            bool fresh = line.Count == 0 || line[line.Count - 1].z < 0f;
            float moved = fresh ? 0f : new Vector2(p.x - line[line.Count - 1].x, p.z - line[line.Count - 1].y).magnitude;
            if (!fresh && moved < step) return false;
            if (!fresh && moved > 1.6f) { line.Add(new Vector4(p.x, p.z, -1f, Clock)); moved = 0f; }
            t.longs += moved;
            line.Add(new Vector4(p.x, p.z, t.longs, Clock));
            return true;
        }

        void BreakTrailLift(BreakTrail t)
        {
            if (t.line.Count > 0 && t.line[t.line.Count - 1].z >= 0f) t.line.Add(new Vector4(t.line[t.line.Count - 1].x, t.line[t.line.Count - 1].y, -1f, Clock));
        }

        void BreakTrailDraw(BreakTrail t)
        {
            if (t.mesh == null) return;
            var line = t.line;
            int old = 0;
            while (old < line.Count && Clock - line[old].w > t.life) old++;
            if (old > 0) line.RemoveRange(0, old);
            grooveV.Clear(); grooveN.Clear(); grooveUv.Clear(); grooveC.Clear(); grooveT.Clear();
            for (int i = 0; i < line.Count; i++)
            {
                if (line[i].z < 0f) continue;
                Vector3 at = new Vector3(line[i].x, t.y, line[i].y);
                bool next = i + 1 < line.Count && line[i + 1].z >= 0f, before = i > 0 && line[i - 1].z >= 0f;
                Vector3 to = next ? new Vector3(line[i + 1].x, t.y, line[i + 1].y) : at, from = before ? new Vector3(line[i - 1].x, t.y, line[i - 1].y) : at;
                Vector3 way = to - from;
                if (way.sqrMagnitude < 1e-8f) way = Vector3.forward;
                way.Normalize();
                var side = new Vector3(way.z, 0f, -way.x) * t.half;
                float age = Clock - line[i].w;
                var c = new Color(Mathf.Clamp01((t.life - age) / 1.1f), Mathf.Max(t.keep, t.heat * Mathf.Exp(-age / t.cool)), 0f, 1f);
                int k = grooveV.Count;
                grooveV.Add(at - side); grooveV.Add(at + side);
                grooveN.Add(Vector3.up); grooveN.Add(Vector3.up);
                float along = line[i].z * 0.055f / t.half;   // (a wider groove is not a longer one: its splinters keep their shape)
                grooveUv.Add(new Vector2(0f, along)); grooveUv.Add(new Vector2(1f, along));
                grooveC.Add(c); grooveC.Add(c);
                if (before && k >= 2) grooveT.AddRange(new[] { k - 2, k, k - 1, k - 1, k, k + 1 });
            }
            t.mesh.Clear();
            bool any = grooveT.Count > 0;
            if (any)
            {
                t.mesh.SetVertices(grooveV); t.mesh.SetNormals(grooveN); t.mesh.SetUVs(0, grooveUv); t.mesh.SetColors(grooveC);
                t.mesh.SetTriangles(grooveT, 0);
                t.mesh.RecalculateBounds();
            }
            t.part.Show(any);
            if (!any) return;
            BreakPaint(t.part, 1f);
            t.part.Apply();
        }

        // ---------------------------------------------------------------- boards heaved up along a split

        Mesh[] meshBreakPlanks;

        /// <summary>Boards as they tear: a long one, a short one, a split one (m; flat in x and y, z their thickness).</summary>
        Mesh[] BreakPlanks() => meshBreakPlanks ??= new[]
        {
            BreakSolid("Torn board", new[] { new Vector2(-0.52f, -0.20f), new Vector2(0.44f, -0.22f), new Vector2(0.56f, -0.05f), new Vector2(0.47f, 0.17f), new Vector2(0.10f, 0.23f), new Vector2(-0.30f, 0.15f), new Vector2(-0.45f, 0.21f) }, 0.075f, 0.004f),
            BreakSolid("Torn short board", new[] { new Vector2(-0.30f, -0.17f), new Vector2(0.27f, -0.19f), new Vector2(0.33f, 0.04f), new Vector2(0.12f, 0.20f), new Vector2(-0.10f, 0.12f), new Vector2(-0.34f, 0.18f) }, 0.07f, 0.004f),
            BreakSolid("Torn split board", new[] { new Vector2(-0.62f, -0.10f), new Vector2(0.20f, -0.13f), new Vector2(0.66f, -0.02f), new Vector2(0.30f, 0.09f), new Vector2(-0.14f, 0.12f), new Vector2(-0.50f, 0.07f) }, 0.06f, 0.004f),
        };

        /// <summary>One board of the square under it heaved up on its far edge: up at once, held, back down. <paramref name="to"/>: the
        /// way to the split (the edge that rises), <paramref name="tilt"/> degrees.</summary>
        void BreakHeave(BreakBoard b, Vector3 at, Vector3 to, float tilt, float size, float late, float hold)
        {
            var wood = BreakWood(b, at);
            if (wood == null || (b.arena != null && Mathf.Max(Mathf.Abs(at.x - b.mid.x), Mathf.Abs(at.z - b.mid.z)) > b.half - 0.25f)) return;
            to.y = 0f;
            if (to.sqrMagnitude < 1e-5f) return;
            to.Normalize();
            var planks = BreakPlanks();
            var part = BreakMake("plank", planks[Random.Range(0, planks.Length)], wood);
            SwordSelfSided(part.tf);
            part.mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
            part.mr.receiveShadows = true;
            part.mr.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.BlendProbes;
            Vector3 axis = Vector3.Cross(to, Vector3.up);
            Quaternion flat = Quaternion.LookRotation(Vector3.up, to) * Quaternion.Euler(0f, 0f, Random.Range(-14f, 14f));
            float deep = 0.19f * size, shake = Random.value * 9f;
            anims.Add(new Ongoing((age, dt) =>
            {
                float a = age - late;
                if (a < 0f) return true;
                if (a > hold + 0.7f) return false;
                float up = a < 0.09f ? a / 0.09f : 1f + 0.16f * Mathf.Exp(-(a - 0.09f) / 0.10f) * Mathf.Cos((a - 0.09f) * 34f + shake), down = Smooth01((a - hold) / 0.7f);
                Quaternion q = Quaternion.AngleAxis(tilt * up * (1f - down), axis) * flat;
                Vector3 hinge = at - to * deep + Vector3.up * (0.012f - 0.10f * down);
                part.tf.SetPositionAndRotation(hinge + q * (Vector3.up * deep), q);
                part.tf.localScale = Vector3.one * size;
                part.Show(true);
                return true;
            }, part.Free));
        }

        // ---------------------------------------------------------------- a square's edge kept red-hot

        /// <summary>A square's edge red-hot for as long as <paramref name="heat"/> says (below 0: over), 0..1.6.</summary>
        void BreakRimHeld(UltShow u, Vector3 at, float side, System.Func<float, float> heat)
        {
            var part = BreakMake("rim held", meshBreakFlat, matBreakRim, BreakInkOf(u));
            float half = side + 0.2f;
            part.tf.position = at;
            part.tf.localScale = new Vector3(half * 2f, 1f, half * 2f);
            anims.Add(new Ongoing((age, dt) =>
            {
                float h = heat(age);
                if (h < 0f) return false;
                BreakPaint(part, 1f);
                part.block.SetFloat(BreakHalfId, half);
                part.block.SetVector(BreakThickId, new Vector4(side, 0f, 0f, 0f));
                part.block.SetFloat(BreakHeatId, h);
                part.block.SetFloat(BreakFlareId, 0f);
                part.block.SetFloat(BreakClockId, RealClock % 600f);
                part.Show(h > 0.01f);
                part.Apply();
                return true;
            }, part.Free));
        }

        void BreakPartsFree()
        {
            if (meshBreakPlanks != null) foreach (var m in meshBreakPlanks) if (m != null) Destroy(m);
            meshBreakPlanks = null;
            if (meshRrLumps != null) foreach (var m in meshRrLumps) if (m != null) Destroy(m);
            meshRrLumps = null;
        }
    }
}
