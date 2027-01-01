using System.Collections.Generic;
using ChessFight.Game;
using ChessFight.Network;
using UnityEngine;
using Kit = ChessFight.RagdollLab.SkillInkKit;

namespace ChessFight.RagdollLab
{
    /// <summary>
    /// R1253, what is seen of the knight when its dance is over, in the user's own words of 2026-12-30: "지침 상태일 때 헥헥거리는 배경
    /// 없는 말풍선이랑 애 표정도 좀 지쳐 보여야 되고" - the breath in letters with nothing behind them, and a tired face: lids half
    /// down, the brows the other way round, ears hanging, its tongue out. (The blue aurora he had asked for with it was too much of a
    /// show, 2026-12-31 13:46: "이펙트도 지나치게 과하고"; what is left of it is the thread of light at its hooves, KrHoofLight.) Drawn only.
    /// </summary>
    public partial class PawnRushSkillFx
    {
        static readonly Color KrBlue = Kit.Hex("#5AB8FF");

        // ---------------------------------------------------------------- the breath in letters

        /// <summary>"헥": the letter alone, popping up by its head on a breath and drifting off, leaning now one way, now the
        /// other.</summary>
        /// <param name="way">from the body to the head: that way they go, off the body</param>
        void KrBreathWord(RagdollPawn by, Vector3 head, Vector3 way, int n, float big)
        {
            if (font == null || kit == null || NoGui) return;
            var text = new Text3D(root, font, Loc.T("헥"), Color.white, 0.2f * big, true);
            var cam0 = ViewCamera;
            // (off to a side of the head as the camera sees it, so that two breaths read as one word)
            Vector3 side = cam0 != null ? cam0.transform.right : Vector3.Cross(Vector3.up, way);
            way = way.sqrMagnitude > 0.01f ? way.normalized : side;
            float hand = Vector3.Dot(way, side) >= 0f ? 1f : -1f, roll = (n % 2 == 0 ? 11f : -9f) * hand;
            Vector3 at = head + side * (hand * (n % 2 == 0 ? 0.1f : 0.34f)) + Vector3.up * (n % 2 == 0 ? 0.3f : 0.38f);
            const float life = 0.86f;
            var f = kit.Run(life, (fx, d) =>
            {
                var cam = ViewCamera;
                float t = fx.age / life, pop = Kit.EaseOutBack(Mathf.Clamp01(fx.age / 0.13f)), gone = Mathf.Clamp01((t - 0.62f) / 0.38f);
                at += (way * 0.2f + Vector3.up * 0.26f) * (d * (1f - 0.6f * t));
                text.Place(at, cam, Mathf.Max(0.01f, pop * (1f + 0.12f * t)), 1f - gone * gone);
                if (cam != null) text.root.rotation = cam.transform.rotation * Quaternion.Euler(0f, 0f, roll + 3f * Mathf.Sin(fx.age * 12f));
                return true;
            });
            f.end = text.Destroy;
        }

        // ---------------------------------------------------------------- the tired face

        static readonly Dictionary<Mesh, Mesh> krTired = new Dictionary<Mesh, Mesh>();

        /// <summary>Puts the tired face on (or takes it off again): the same body, its eyes, brows and ears another way.</summary>
        void KrFace(RagdollPawn by, KrShow show, bool tired)
        {
            var skin = by != null ? by.skin as SkinnedMeshRenderer : null;
            if (skin == null) return;
            if (!tired)
            {
                if (show.faceWas != null && skin.sharedMesh == show.faceOn) skin.sharedMesh = show.faceWas;
                show.faceWas = show.faceOn = null;
                return;
            }
            if (show.faceWas != null) return;
            var was = skin.sharedMesh;
            var on = KrTiredMesh(was, skin.bones);
            if (on == null) return;
            show.faceWas = was;
            show.faceOn = on;
            skin.sharedMesh = on;
        }

        /// <summary>That mesh with a tired face (made once): of the knight's head its separate parts are known by where they
        /// are - the ears highest, the cheek lowest, the glint smallest, of the two left the brow over the eye. Null when the
        /// head is not built so.</summary>
        static Mesh KrTiredMesh(Mesh from, Transform[] bones)
        {
            if (from == null || !from.isReadable) return null;
            if (krTired.TryGetValue(from, out var made)) return made;
            krTired[from] = null;
            int headBone = System.Array.FindIndex(bones, b => b != null && b.name.EndsWith("Head", System.StringComparison.Ordinal));
            var v = new List<Vector3>();
            var n = new List<Vector3>();
            var uv = new List<Vector2>();
            from.GetVertices(v);
            from.GetNormals(n);
            from.GetUVs(0, uv);
            var weights = new List<BoneWeight>(from.boneWeights);
            var tris = new List<int>(from.triangles);
            if (headBone < 0 || n.Count != v.Count || uv.Count != v.Count || weights.Count != v.Count || from.subMeshCount != 1) return null;

            // Its parts: what hangs together by corners at the same place.
            float fine = 20000f / Mathf.Max(1e-6f, from.bounds.size.magnitude);
            var at = new Dictionary<Vector3Int, int>(v.Count);
            var up = new int[v.Count];
            for (int i = 0; i < v.Count; i++)
            {
                var key = Vector3Int.RoundToInt(v[i] * fine);
                if (!at.TryGetValue(key, out int same)) at[key] = same = i;
                up[i] = same;
            }
            int Top(int i)
            {
                while (up[i] != i) i = up[i] = up[up[i]];
                return i;
            }
            for (int i = 0; i < tris.Count; i += 3)
            {
                int a = Top(tris[i]);
                up[Top(tris[i + 1])] = a;
                up[Top(tris[i + 2])] = a;
            }
            var parts = new Dictionary<int, List<int>>();
            for (int i = 0; i < v.Count; i++)
            {
                int t = Top(i);
                if (!parts.TryGetValue(t, out var list)) parts[t] = list = new List<int>();
                list.Add(i);
            }
            var left = new List<List<int>>();
            var right = new List<List<int>>();
            foreach (var list in parts.Values)
            {
                Vector3 c = Middle(v, list);
                if (weights[list[0]].boneIndex0 != headBone || Mathf.Abs(c.x) < 0.02f * from.bounds.size.z) continue;
                (c.x > 0f ? right : left).Add(list);
            }
            if (left.Count != 5 || right.Count != 5) return null;
            float unit = 0f;
            int eyeUv = -1, cheekUv = -1;
            foreach (var side in new[] { left, right })
            {
                side.Sort((a, b) => Middle(v, b).z.CompareTo(Middle(v, a).z));
                var ear = side[0];
                side.RemoveAt(0);
                side.Sort((a, b) => Spread(v, a).CompareTo(Spread(v, b)));
                var glint = side[0];
                side.RemoveAt(0);
                side.Sort((a, b) => Middle(v, b).z.CompareTo(Middle(v, a).z));
                List<int> brow = side[0], eye = side[1], cheek = side[2];
                Vector3 c = Middle(v, eye);
                float sign = Mathf.Sign(c.x);
                // The eye's own plane: outward is where it is thinnest.
                Vector3 outward = Vector3.right * sign;
                float thin = float.MaxValue;
                for (int deg = -80; deg <= 80; deg += 4)
                {
                    Vector3 way = Quaternion.AngleAxis(deg, Vector3.forward) * (Vector3.right * sign);
                    float sum = 0f;
                    for (int i = 0; i < eye.Count; i += 5)
                    {
                        float s = Vector3.Dot(v[eye[i]] - c, way);
                        sum += s * s;
                    }
                    if (sum >= thin) continue;
                    thin = sum;
                    outward = way;
                }
                Vector3 high = Vector3.forward, ahead = Vector3.Cross(high, outward).normalized;
                if (ahead.y > 0f) ahead = -ahead;   // (the model looks along -y, up is z)
                float tall = 0f, wide = 0f;
                foreach (int i in eye)
                {
                    tall = Mathf.Max(tall, Mathf.Abs(Vector3.Dot(v[i] - c, high)));
                    wide = Mathf.Max(wide, Mathf.Abs(Vector3.Dot(v[i] - c, ahead)));
                }
                unit = tall / 0.051f;   // (a metre, in this mesh)
                eyeUv = eye[0];
                cheekUv = cheek[0];
                // The lid: the upper half drawn down onto a line that hangs toward the back.
                float Lid(Vector3 p) => tall * (0.02f + 0.3f * Mathf.Clamp(Vector3.Dot(p - c, ahead) / wide, -1f, 1f));
                foreach (int i in eye)
                {
                    float h = Vector3.Dot(v[i] - c, high), lid = Lid(v[i]);
                    if (h > lid) v[i] += high * ((h - lid) * -0.94f);
                }
                Vector3 g = Middle(v, glint), to = c + high * (-0.42f * tall) + ahead * (0.25f * wide);
                Vector3 move = to - g;
                move -= outward * Vector3.Dot(move, outward);
                foreach (int i in glint) v[i] = g + (v[i] - g) * 0.62f + move;
                // The brow: as steep as it scowled, now the other way: up in front, down behind.
                Vector3 b = Middle(v, brow);
                float ah = 0f, aa = 0f;
                foreach (int i in brow)
                {
                    float a = Vector3.Dot(v[i] - b, ahead);
                    ah += a * Vector3.Dot(v[i] - b, high);
                    aa += a * a;
                }
                float turn = 24f - Mathf.Atan2(ah, aa) * Mathf.Rad2Deg;
                float cos = Mathf.Cos(turn * Mathf.Deg2Rad), sin = Mathf.Sin(turn * Mathf.Deg2Rad);
                Vector3 Turned(Vector3 p)
                {
                    float a = Vector3.Dot(p, ahead), h = Vector3.Dot(p, high);
                    return p + ahead * (a * cos - h * sin - a) + high * (a * sin + h * cos - h);
                }
                foreach (int i in brow)
                {
                    v[i] = b + Turned(v[i] - b) + high * (0.012f * unit);
                    n[i] = Turned(n[i]);
                }
                // The cheeks flushed; the ears hanging out to the sides.
                Vector3 ch = Middle(v, cheek);
                foreach (int i in cheek) v[i] = ch + (v[i] - ch) * 1.35f;
                Vector3 e = Middle(v, ear), root = new Vector3(e.x * 0.72f, e.y, e.z - 0.082f * unit);
                Quaternion hang = Quaternion.AngleAxis(82f * sign, Vector3.up) * Quaternion.AngleAxis(-14f, Vector3.right);
                foreach (int i in ear)
                {
                    v[i] = root + hang * (v[i] - root);
                    n[i] = hang * n[i];
                }
            }
            // The mouth open under its nose, the tongue out of it to one side.
            void Round(Vector3 c, Vector3 half, int uvOf, System.Func<Vector3, Vector3> bend)
            {
                const int around = 12, along = 8;
                int first = v.Count;
                for (int i = 0; i <= along; i++)
                    for (int k = 0; k <= around; k++)
                    {
                        float a = Mathf.PI * i / along, q = 2f * Mathf.PI * k / around;
                        Vector3 d = new Vector3(Mathf.Sin(a) * Mathf.Cos(q), Mathf.Sin(a) * Mathf.Sin(q), Mathf.Cos(a));
                        v.Add(c + bend(Vector3.Scale(d, half)) * unit);
                        n.Add(new Vector3(d.x / half.x, d.y / half.y, d.z / half.z).normalized);
                        uv.Add(uv[uvOf]);
                        weights.Add(new BoneWeight { boneIndex0 = headBone, weight0 = 1f });
                    }
                for (int i = 0; i < along; i++)
                    for (int k = 0; k < around; k++)
                    {
                        int a = first + i * (around + 1) + k, r = a + around + 1;
                        tris.Add(a); tris.Add(r); tris.Add(a + 1);
                        tris.Add(a + 1); tris.Add(r); tris.Add(r + 1);
                    }
            }
            Vector3 mouth = new Vector3(0f, -0.302f, 0.622f) * unit;
            Round(mouth, new Vector3(0.036f, 0.02f, 0.017f), eyeUv, p => p);
            Round(mouth + new Vector3(0.014f, -0.012f, -0.046f) * unit, new Vector3(0.024f, 0.009f, 0.056f), cheekUv, p => p + new Vector3(0.1f * -p.z, -4.5f * p.z * p.z, 0f));

            var m = new Mesh { name = from.name + " (tired)", hideFlags = HideFlags.HideAndDontSave };
            m.indexFormat = v.Count > 65000 ? UnityEngine.Rendering.IndexFormat.UInt32 : UnityEngine.Rendering.IndexFormat.UInt16;
            m.SetVertices(v);
            m.SetNormals(n);
            m.SetUVs(0, uv);
            m.boneWeights = weights.ToArray();
            m.bindposes = from.bindposes;
            m.SetTriangles(tris, 0);
            m.bounds = from.bounds;
            if (from.tangents.Length > 0) m.RecalculateTangents();
            krTired[from] = m;
            return m;
        }

        static Vector3 Middle(List<Vector3> v, List<int> of)
        {
            Vector3 lo = v[of[0]], hi = lo;
            foreach (int i in of)
            {
                lo = Vector3.Min(lo, v[i]);
                hi = Vector3.Max(hi, v[i]);
            }
            return (lo + hi) * 0.5f;
        }

        static float Spread(List<Vector3> v, List<int> of)
        {
            Vector3 lo = v[of[0]], hi = lo;
            foreach (int i in of)
            {
                lo = Vector3.Min(lo, v[i]);
                hi = Vector3.Max(hi, v[i]);
            }
            return (hi - lo).sqrMagnitude;
        }
    }
}
