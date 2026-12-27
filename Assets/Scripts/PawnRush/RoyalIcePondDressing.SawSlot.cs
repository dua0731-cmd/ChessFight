using System;
using System.Collections;
using System.Collections.Generic;
using ChessFight.Gameplay;
using UnityEngine;
using UnityEngine.Rendering;
using T = ChessFight.PawnRush.RoyalIcePondTimes;

namespace ChessFight.PawnRush
{
    // R1120 12-22, the user on a picture of the saw cart: "톱니가 돌 때 나무 판에 걸리므로 톱니 도는 쪽은 들어가게". The blade (its axle
    // 0.75 m ahead of the cart, 0.55 m round) reaches 0.35 m into the crate behind it. A slot is cut into the crate's models
    // where it turns - out of the meshes as they hang here, near and far, so the cut stays when the cart is exported again from
    // its source - and lined with iron, its mouth framed in the cart's gold. The blade and its hub turn on the obstacle clock on
    // their axle, a smear of teeth over them. Pictures only.
    public sealed partial class RoyalIcePondDressing
    {
        public const float SlotHalf = .085f, SlotBack = .14f, SlotFoot = .10f, SlotTop = 1.06f, SlotFront = .66f;   // the cart's frame (m)
        public const float BladeY = .45f, BladeZ = .75f, BladeR = .55f;
        // 13.8 degrees a frame at 60 fps: a tooth and a little (28 teeth), so the teeth seem to creep forward, never back
        public const float BladeSpin = 828f;

        static readonly Action<RoyalIcePondDressing> SawSlots = d => d.StartCoroutine(d.CutSawSlots());

        // The checks: triangles of the crate found in the blade's way after the cut (0), and the cut's edges made.
        public int SlotTriangles { get; private set; }
        public bool SlotsCut { get; private set; }

        IEnumerator CutSawSlots()
        {
            while (!ZFixDone) yield return null;        // it swaps meshes by their number of corners
            var cut = new Dictionary<Mesh, Mesh>();
            var box = new Bounds();
            box.SetMinMax(new Vector3(-SlotHalf, SlotFoot, SlotBack), new Vector3(SlotHalf, SlotTop, SlotFront));
            foreach (var cart in GetComponentsInChildren<IceSawCart>(true))
            {
                var model = ModelOn(cart.transform, "ip_saw_cart");
                if (model == null) continue;
                Transform blade = null, hub = null;
                foreach (var mf in model.GetComponentsInChildren<MeshFilter>(true))
                {
                    if (mf.name == "ip saw blade") { blade = mf.transform; continue; }
                    if (mf.name == "ip saw blade hub") { hub = mf.transform; continue; }
                    var src = mf.sharedMesh;
                    if (src == null || !src.isReadable) continue;
                    if (!cut.TryGetValue(src, out var made))
                    {
                        int touched = 0;
                        made = Without(src, cart.transform.worldToLocalMatrix * mf.transform.localToWorldMatrix, box, ref touched);
                        SlotTriangles += touched;
                        cut[src] = made;
                    }
                    if (made != null) mf.sharedMesh = made;
                }
                SlotLining(cart.transform);
                if (blade == null) continue;
                var axle = new GameObject("IP saw axle (model)").transform;
                axle.SetParent(cart.transform, false);
                axle.localPosition = new Vector3(0f, BladeY, BladeZ);
                blade.SetParent(axle, true);
                if (hub != null) hub.SetParent(axle, true);
                axle.gameObject.AddComponent<SawBladeSpin>().Configure(cart.Rail, SmearOn(cart.transform));
            }
            SlotsCut = true;
        }

        struct Corner { public Vector3 at, p, n; public Vector4 t, uv; public Color c; }

        static Corner Mix(Corner a, Corner b, float k) => new Corner
        {
            at = Vector3.Lerp(a.at, b.at, k), p = Vector3.Lerp(a.p, b.p, k), n = Vector3.Lerp(a.n, b.n, k).normalized,
            t = new Vector4(Mathf.Lerp(a.t.x, b.t.x, k), Mathf.Lerp(a.t.y, b.t.y, k), Mathf.Lerp(a.t.z, b.t.z, k), a.t.w),
            uv = Vector4.Lerp(a.uv, b.uv, k), c = Color.Lerp(a.c, b.c, k)
        };

        // `src` with what lies in `box` (the cart's frame; toCart: the mesh's to it) taken out; null when nothing does. A
        // triangle partly in it is split along the box's faces.
        static Mesh Without(Mesh src, Matrix4x4 toCart, Bounds box, ref int touched)
        {
            var pos = new List<Vector3>(); src.GetVertices(pos);
            var nrm = new List<Vector3>(); src.GetNormals(nrm);
            var tan = new List<Vector4>(); src.GetTangents(tan);
            var col = new List<Color>(); src.GetColors(col);
            var uv = new List<Vector4>(); src.GetUVs(0, uv);
            int n0 = pos.Count, before = touched;
            bool hasN = nrm.Count == n0, hasT = tan.Count == n0, hasC = col.Count == n0, hasU = uv.Count == n0;
            var at = new Vector3[n0];
            for (int i = 0; i < n0; i++) at[i] = toCart.MultiplyPoint3x4(pos[i]);
            var subs = new List<int>[src.subMeshCount];
            Corner Get(int i) => new Corner { at = at[i], p = pos[i], n = hasN ? nrm[i] : Vector3.up, t = hasT ? tan[i] : default, uv = hasU ? uv[i] : default, c = hasC ? col[i] : Color.white };
            int Put(Corner c)
            {
                pos.Add(c.p); if (hasN) nrm.Add(c.n); if (hasT) tan.Add(c.t); if (hasC) col.Add(c.c); if (hasU) uv.Add(c.uv);
                return pos.Count - 1;
            }
            for (int s = 0; s < subs.Length; s++)
            {
                var from = src.GetTriangles(s);
                var to = subs[s] = new List<int>(from.Length);
                for (int k = 0; k < from.Length; k += 3)
                {
                    int a = from[k], b = from[k + 1], c = from[k + 2];
                    var tb = new Bounds(at[a], Vector3.zero);
                    tb.Encapsulate(at[b]); tb.Encapsulate(at[c]);
                    if (!tb.Intersects(box)) { to.Add(a); to.Add(b); to.Add(c); continue; }
                    var inside = new List<Corner> { Get(a), Get(b), Get(c) };
                    var kept = new List<List<Corner>>();
                    for (int f = 0; f < 6 && inside.Count >= 3; f++)
                    {
                        int axis = f / 2;
                        float sign = f % 2 == 0 ? 1f : -1f, limit = f % 2 == 0 ? box.max[axis] : -box.min[axis];
                        var on = new List<Corner>(); var off = new List<Corner>();
                        for (int i = 0; i < inside.Count; i++)
                        {
                            Corner p = inside[i], q = inside[(i + 1) % inside.Count];
                            float fp = sign * p.at[axis] - limit, fq = sign * q.at[axis] - limit;
                            if (fp <= 0f) on.Add(p);
                            if (fp >= 0f) off.Add(p);
                            if (fp < 0f && fq > 0f || fp > 0f && fq < 0f)
                            {
                                var m = Mix(p, q, fp / (fp - fq));
                                on.Add(m); off.Add(m);
                            }
                        }
                        if (off.Count >= 3) kept.Add(off);
                        inside = on;
                    }
                    if (inside.Count < 3) { to.Add(a); to.Add(b); to.Add(c); continue; }   // only its bounds touched the box
                    touched++;
                    foreach (var piece in kept)
                    {
                        int first = Put(piece[0]), last = Put(piece[1]);
                        for (int i = 2; i < piece.Count; i++) { int next = Put(piece[i]); to.Add(first); to.Add(last); to.Add(next); last = next; }
                    }
                }
            }
            if (touched == before) return null;
            var made = new Mesh { name = src.name + " (slot)", indexFormat = pos.Count > 65535 ? IndexFormat.UInt32 : IndexFormat.UInt16 };
            made.SetVertices(pos);
            if (hasN) made.SetNormals(nrm);
            if (hasT) made.SetTangents(tan);
            if (hasC) made.SetColors(col);
            if (hasU) made.SetUVs(0, uv);
            made.subMeshCount = subs.Length;
            for (int s = 0; s < subs.Length; s++) made.SetTriangles(subs[s], s, false);
            made.RecalculateBounds();
            return made;
        }

        // The slot's lining: iron cheeks, back and top just outside the cut, and a gold frame round its mouth.
        void SlotLining(Transform cart)
        {
            var holder = new GameObject("IP saw slot (model)").transform;
            holder.SetParent(cart, false);
            const float t = .014f, y0 = .42f;
            var iron = new List<Bounds>(); var gold = new List<Bounds>();
            static Bounds B(float x0, float x1, float yLow, float yHigh, float z0, float z1)
            {
                var b = new Bounds();
                b.SetMinMax(new Vector3(x0, yLow, z0), new Vector3(x1, yHigh, z1));
                return b;
            }
            foreach (float s in new[] { -1f, 1f })
            {
                float a = s * (SlotHalf - .002f), c = s * (SlotHalf + t), g0 = s * (SlotHalf + .004f), g1 = s * (SlotHalf + .034f);
                iron.Add(B(Mathf.Min(a, c), Mathf.Max(a, c), y0, SlotTop + t, SlotBack - t, .556f));
                gold.Add(B(Mathf.Min(g0, g1), Mathf.Max(g0, g1), .612f, SlotTop + .036f, .478f, .534f));
            }
            iron.Add(B(-SlotHalf, SlotHalf, y0, SlotTop + t, SlotBack - t, SlotBack + .002f));
            iron.Add(B(-SlotHalf, SlotHalf, SlotTop - .002f, SlotTop + t, SlotBack - t, .52f));
            gold.Add(B(-SlotHalf - .034f, SlotHalf + .034f, SlotTop + .004f, SlotTop + .036f, .478f, .536f));
            foreach (var (boxes, slot, bevel) in new[] { (iron, "iron", .003f), (gold, "gold", .008f) })
            {
                var go = new GameObject("IP saw slot " + slot);
                go.transform.SetParent(holder, false);
                go.AddComponent<MeshFilter>().sharedMesh = Bevelled(boxes, bevel, "IP saw slot " + slot);
                go.AddComponent<MeshRenderer>().sharedMaterial = Library("IP_" + slot);
            }
        }

        // Boxes with their edges taken off, one mesh, a metre of texture a metre.
        static Mesh Bevelled(List<Bounds> boxes, float bevel, string label)
        {
            var v = new List<Vector3>(); var n = new List<Vector3>(); var uv = new List<Vector2>(); var tri = new List<int>();
            void Face(Vector3 normal, params Vector3[] p)
            {
                if (Vector3.Dot(Vector3.Cross(p[1] - p[0], p[2] - p[0]), normal) < 0f) Array.Reverse(p);
                int first = v.Count;
                foreach (var q in p)
                {
                    v.Add(q); n.Add(normal);
                    uv.Add(Mathf.Abs(normal.x) > .7f ? new Vector2(q.z, q.y) : Mathf.Abs(normal.y) > .7f ? new Vector2(q.x, q.z) : new Vector2(q.x, q.y));
                }
                for (int i = 2; i < p.Length; i++) { tri.Add(first); tri.Add(first + i - 1); tri.Add(first + i); }
            }
            foreach (var b in boxes)
            {
                Vector3 c = b.center, h = b.extents, i = h - Vector3.one * Mathf.Min(bevel, Mathf.Min(h.x, Mathf.Min(h.y, h.z)) * .6f);
                Vector3 At(Vector3 s, int full) { var p = c; for (int k = 0; k < 3; k++) p[k] += s[k] * (k == full ? h[k] : i[k]); return p; }
                for (int a = 0; a < 3; a++)
                {
                    int e = (a + 1) % 3, f = (a + 2) % 3;
                    foreach (float s in new[] { -1f, 1f })
                    {
                        Vector3 S(float u, float w) { var q = Vector3.zero; q[a] = s; q[e] = u; q[f] = w; return q; }
                        var normal = Vector3.zero; normal[a] = s;
                        Face(normal, At(S(-1, -1), a), At(S(1, -1), a), At(S(1, 1), a), At(S(-1, 1), a));
                        foreach (float u in new[] { -1f, 1f })
                        {
                            var edge = normal; edge[e] = u;
                            Face(edge.normalized, At(S(u, -1), a), At(S(u, 1), a), At(S(u, 1), e), At(S(u, -1), e));
                        }
                    }
                }
                for (int k = 0; k < 8; k++)
                {
                    var s = new Vector3((k & 1) == 0 ? -1 : 1, (k & 2) == 0 ? -1 : 1, (k & 4) == 0 ? -1 : 1);
                    Face(s.normalized, At(s, 0), At(s, 1), At(s, 2));
                }
            }
            var m = new Mesh { name = label };
            m.SetVertices(v); m.SetNormals(n); m.SetUVs(0, uv); m.SetTriangles(tri, 0);
            m.RecalculateBounds(); m.RecalculateTangents();
            return m;
        }

        // The teeth's smear: a disc either side of the blade; null without its shader.
        static Material SmearOn(Transform cart)
        {
            var shader = Resources.Load<Shader>("RoyalIcePond/Fx/IP_SawBlur");
            if (shader == null || !shader.isSupported) return null;
            var m = new Mesh { name = "IP saw smear" };
            var v = new List<Vector3>(); var uv = new List<Vector2>(); var tri = new List<int>();
            foreach (float x in new[] { -.0125f, .0125f })
            {
                int first = v.Count;
                foreach (var q in new[] { new Vector2(-1, -1), new Vector2(1, -1), new Vector2(1, 1), new Vector2(-1, 1) }) { v.Add(new Vector3(x, q.y * BladeR, q.x * BladeR)); uv.Add(q); }
                tri.AddRange(new[] { first, first + 1, first + 2, first, first + 2, first + 3 });
            }
            m.SetVertices(v); m.SetUVs(0, uv); m.SetTriangles(tri, 0); m.RecalculateBounds();
            var go = new GameObject("IP saw smear (model)");
            go.transform.SetParent(cart, false);
            go.transform.localPosition = new Vector3(0f, BladeY, BladeZ);
            go.AddComponent<MeshFilter>().sharedMesh = m;
            var r = go.AddComponent<MeshRenderer>();
            var made = new Material(shader) { name = "IP saw smear" };
            r.sharedMaterial = made;
            r.shadowCastingMode = ShadowCastingMode.Off;
            return made;
        }
    }

    // An ice saw's blade on its axle, by the obstacle clock: the teeth at its foot run forward into the ice and come up in front.
    public sealed class SawBladeSpin : MonoBehaviour
    {
        Material smear;

        public int Rail { get; private set; }

        public void Configure(int rail, Material teeth)
        {
            Rail = rail;
            smear = teeth;
            LateUpdate();
        }

        void LateUpdate()
        {
            float deg = (float)T.Mod(ObstacleClock.Now * RoyalIcePondDressing.BladeSpin, 360.0);
            transform.localRotation = Quaternion.Euler(-deg, 0f, 0f);
            if (smear != null) smear.SetFloat("_Turn", deg * Mathf.Deg2Rad);
        }

        void OnDestroy()
        {
            if (smear != null) Destroy(smear);
        }
    }
}
