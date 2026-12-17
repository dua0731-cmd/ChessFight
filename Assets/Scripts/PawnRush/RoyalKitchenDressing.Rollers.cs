using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using T = ChessFight.PawnRush.RoyalKitchenTimes;

namespace ChessFight.PawnRush
{
    // The drums' cradle rollers turn (R1097 12-17, the user: "눕힌 솥 굴 바닥에 굴리는 거 밑에도 같이 돌아가면서 상호작용 할
    // 수 있게 해"). rk_k1_scullery's "RK drum cradle" is one mesh: rollers, iron collars, bearing blocks, axle pins, side
    // beams and brackets. Once the z-fighting pushes are in (they are keyed on that mesh as exported), each of its meshes -
    // the near one and its far LOD half - is cut: every triangle whose three corners lie on one roller (within RollerR +
    // Reach of its axis, between its ends) goes into that roller's own mesh, hung on the builder's
    // "RK cradle roller <n> turning" (CradleRoller turns it on the drum clock); the cradle keeps the rest. The cradle's
    // copy keeps its name, vertex and index counts (the cut triangles collapse onto one corner), so the z-fighting scan
    // still keys it as the exported mesh. Pictures only: the roller colliders are the builder's.
    public sealed partial class RoyalKitchenDressing
    {
        const string CradleMesh = "RK drum cradle";
        const float RollerReach = .02f, RollerEnds = .03f;

        // the far LOD halves of the cut rollers, with their near ones (a LOD group per roller)
        public readonly List<LODGroup> RollerLods = new List<LODGroup>();

        // Called by ZFix.cs just before ZFixDone, so the editor's pictures and scan see the rollers cut.
        void CutCradleRollers()
        {
            var scullery = ModelOn(Kitchen, "rk_k1_scullery");
            var rollers = GetComponentsInChildren<CradleRoller>(true);
            if (scullery == null || rollers.Length == 0) return;
            var turning = new Transform[2 * T.Drums];
            foreach (var r in rollers)
                if (r.Index >= 0 && r.Index < turning.Length) turning[r.Index] = r.Turning;
            var near = new MeshRenderer[turning.Length];
            var far = new MeshRenderer[turning.Length];
            int cut = 0, meshes = 0;
            foreach (var mf in scullery.GetComponentsInChildren<MeshFilter>(true))
            {
                if (mf.name != CradleMesh) continue;
                bool isFar = mf.transform.parent != null && mf.transform.parent.name == CradleMesh;
                int n = CutRollers(mf, turning, isFar ? far : near, isFar ? " LOD1" : "");
                if (n > 0) { cut += n; meshes++; }
            }
            int groups = 0;
            for (int k = 0; k < turning.Length; k++)
            {
                if (near[k] == null) continue;
                var group = turning[k].gameObject.AddComponent<LODGroup>();
                group.SetLODs(far[k] != null
                    ? new[] { new LOD(.5f, new Renderer[] { near[k] }), new LOD(CullBelow, new Renderer[] { far[k] }) }
                    : new[] { new LOD(CullBelow, new Renderer[] { near[k] }) });
                group.RecalculateBounds();
                if (far[k] != null)
                {
                    float height = group.size / (2f * LodSwitch * Mathf.Tan(LodFov * .5f * Mathf.Deg2Rad));
                    group.SetLODs(new[] { new LOD(Mathf.Clamp(height, CullBelow + .001f, .99f), new Renderer[] { near[k] }),
                                          new LOD(CullBelow, new Renderer[] { far[k] }) });
                }
                RollerLods.Add(group);
                groups++;
            }
            Debug.Log("[왕궁 주방 입히기] 드럼 받침 굴림대: 메시 " + meshes + "개에서 삼각형 " + cut + "개를 굴림대 " + groups + "개로 떼어 드럼과 반대로 돌림");
        }

        // Which roller (0 .. 2 * Drums - 1) a point in the kitchen's frame lies on, or -1.
        static int RollerAt(Vector3 k)
        {
            float west = k.x - (T.DrumX - T.CradleX), east = k.x - (T.DrumX + T.CradleX), dy = k.y - T.CradleY;
            bool isWest = Mathf.Abs(west) < Mathf.Abs(east);
            float dx = isWest ? west : east, reach = T.RollerR + RollerReach;
            if (dx * dx + dy * dy > reach * reach) return -1;
            for (int i = 0; i < T.Drums; i++)
            {
                float s = T.DrumStart(i);
                if (k.z >= s + T.CradleInset - RollerEnds && k.z <= s + T.DrumL - T.CradleInset + RollerEnds)
                    return (isWest ? 0 : T.Drums) + i;
            }
            return -1;
        }

        int CutRollers(MeshFilter mf, Transform[] turning, MeshRenderer[] into, string suffix)
        {
            var src = mf.sharedMesh;
            var view = mf.GetComponent<MeshRenderer>();
            if (src == null || !src.isReadable || view == null) return 0;
            var pos = new List<Vector3>(); src.GetVertices(pos);
            var nrm = new List<Vector3>(); src.GetNormals(nrm);
            var tan = new List<Vector4>(); src.GetTangents(tan);
            var col = new List<Color>(); src.GetColors(col);
            int n0 = pos.Count;
            bool hasN = nrm.Count == n0, hasT = tan.Count == n0, hasC = col.Count == n0;
            var uvs = new List<Vector4>[8];
            for (int c = 0; c < 8; c++)
            {
                var attr = (UnityEngine.Rendering.VertexAttribute)((int)UnityEngine.Rendering.VertexAttribute.TexCoord0 + c);
                if (!src.HasVertexAttribute(attr)) continue;
                uvs[c] = new List<Vector4>();
                src.GetUVs(c, uvs[c]);
                if (uvs[c].Count != n0) uvs[c] = null;
            }

            var toKitchen = Kitchen.worldToLocalMatrix * mf.transform.localToWorldMatrix;
            var owner = new int[n0];
            for (int v = 0; v < n0; v++) owner[v] = RollerAt(toKitchen.MultiplyPoint3x4(pos[v]));

            var pieces = new Piece[turning.Length];
            var subs = new int[src.subMeshCount][];
            int cut = 0;
            for (int s = 0; s < subs.Length; s++)
            {
                var tris = subs[s] = src.GetTriangles(s);
                for (int t = 0; t + 2 < tris.Length; t += 3)
                {
                    int a = tris[t], b = tris[t + 1], c = tris[t + 2], o = owner[a];
                    if (o < 0 || owner[b] != o || owner[c] != o || turning[o] == null) continue;
                    var p = pieces[o] ??= new Piece(subs.Length);
                    p.tris[s].Add(p.Corner(a)); p.tris[s].Add(p.Corner(b)); p.tris[s].Add(p.Corner(c));
                    tris[t + 1] = tris[t + 2] = a;   // collapsed in the cradle
                    cut++;
                }
            }
            if (cut == 0) return 0;

            var rest = Instantiate(src);
            rest.name = src.name;
            for (int s = 0; s < subs.Length; s++) rest.SetTriangles(subs[s], s, false);
            rest.UploadMeshData(false);
            mf.sharedMesh = rest;

            var mats = view.sharedMaterials;
            var block = new MaterialPropertyBlock();
            view.GetPropertyBlock(block);
            for (int o = 0; o < pieces.Length; o++)
            {
                var p = pieces[o];
                if (p == null) continue;
                // the roller's own frame (its turning object, at its rest turn): the builder's roller axis, kitchen-aligned
                var host = turning[o];
                var frame = Matrix4x4.TRS(host.position, host.parent != null ? host.parent.rotation : Quaternion.identity, Vector3.one);
                var toRoller = frame.inverse * mf.transform.localToWorldMatrix;
                bool mirrored = toRoller.determinant < 0f;
                var m = new Mesh { name = CradleMesh + " roller " + (o + 1) + suffix };
                var P = new List<Vector3>(p.from.Count);
                var N = hasN ? new List<Vector3>(p.from.Count) : null;
                var Tn = hasT ? new List<Vector4>(p.from.Count) : null;
                var C = hasC ? new List<Color>(p.from.Count) : null;
                foreach (int v in p.from)
                {
                    P.Add(toRoller.MultiplyPoint3x4(pos[v]));
                    if (hasN) N.Add(toRoller.MultiplyVector(nrm[v]).normalized);
                    if (hasT)
                    {
                        var d = toRoller.MultiplyVector(tan[v]).normalized;
                        Tn.Add(new Vector4(d.x, d.y, d.z, mirrored ? -tan[v].w : tan[v].w));
                    }
                    if (hasC) C.Add(col[v]);
                }
                m.SetVertices(P);
                if (hasN) m.SetNormals(N);
                if (hasT) m.SetTangents(Tn);
                if (hasC) m.SetColors(C);
                for (int c = 0; c < 8; c++)
                {
                    if (uvs[c] == null) continue;
                    var U = new List<Vector4>(p.from.Count);
                    foreach (int v in p.from) U.Add(uvs[c][v]);
                    m.SetUVs(c, U);
                }
                var used = new List<Material>();
                var lists = new List<List<int>>();
                for (int s = 0; s < p.tris.Length; s++)
                {
                    if (p.tris[s].Count == 0) continue;
                    if (mirrored)
                        for (int t = 0; t + 2 < p.tris[s].Count; t += 3)
                            (p.tris[s][t + 1], p.tris[s][t + 2]) = (p.tris[s][t + 2], p.tris[s][t + 1]);
                    lists.Add(p.tris[s]);
                    used.Add(s < mats.Length ? mats[s] : null);
                }
                m.subMeshCount = lists.Count;
                for (int s = 0; s < lists.Count; s++) m.SetTriangles(lists[s], s, false);
                m.RecalculateBounds();
                m.UploadMeshData(false);

                var go = new GameObject(m.name);
                go.layer = view.gameObject.layer;
                go.transform.SetParent(host, false);
                // at the roller's rest turn under `host`: posed by the clock alone (CradleRoller), as every device picture is
                go.AddComponent<MeshFilter>().sharedMesh = m;
                var r = go.AddComponent<MeshRenderer>();
                r.sharedMaterials = used.ToArray();
                r.shadowCastingMode = view.shadowCastingMode;
                r.receiveShadows = view.receiveShadows;
                r.lightProbeUsage = view.lightProbeUsage;
                r.reflectionProbeUsage = view.reflectionProbeUsage;
                r.renderingLayerMask = view.renderingLayerMask;
                if (!block.isEmpty) r.SetPropertyBlock(block);
                into[o] = r;
            }
            return cut;
        }

        sealed class Piece
        {
            public readonly List<int> from = new List<int>();
            public readonly List<int>[] tris;
            readonly Dictionary<int, int> at = new Dictionary<int, int>();

            public Piece(int subMeshes)
            {
                tris = new List<int>[subMeshes];
                for (int s = 0; s < subMeshes; s++) tris[s] = new List<int>();
            }

            public int Corner(int v)
            {
                if (!at.TryGetValue(v, out int i))
                {
                    i = from.Count;
                    at[v] = i;
                    from.Add(v);
                }
                return i;
            }
        }
    }
}
