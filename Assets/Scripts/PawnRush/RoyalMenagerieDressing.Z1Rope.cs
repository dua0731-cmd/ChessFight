using System;
using System.Collections.Generic;
using UnityEngine;
using T = ChessFight.PawnRush.RoyalMenagerieTimes;

namespace ChessFight.PawnRush
{
    // Zone 1's meat ropes, tied to the lumps (R1121 map production, 2026-12-21: the user, having played it, "호랑이 구간에
    // 줄이 고기랑 매달려 있지 않고 바닥에 줄이 따로 놀아 상호작용 시켜"). The rope used to be part of RM_Z1_Lines, lying still
    // in its groove while the lump slid over it. Now every line's rope is a mesh laid along the groove (the builder's
    // pieces: from the winch, WinchR - 0.6, down to the post by the rail) and redrawn each frame from the lump: from the
    // winch it rises out of the groove to the lashing on the lump's bone (rm_z1_tigers.py "RM meat lashing"), runs through
    // the ham to the rope ring's underside and goes on along the ground to the post; and its lay runs with the lump (the
    // texture slides as far as the lump moves), so the lump is towed by it. While a tiger has it in its mouth the rope goes
    // where that is, curving out of its groove over SideWay metres (12-25: there is one lump, on the ground or in its teeth).
    // A picture of the clock-driven lump only: nothing to send online, no colliders.
    public sealed partial class RoyalMenagerieDressing
    {
        static readonly Action<RoyalMenagerieDressing> TigerZoneRopes = d =>
        {
            var rope = d.Library("RM | rope");
            for (int k = 0; k < T.LineB.Length; k++)
            {
                var meats = d.FindAll("RM meat " + k);
                if (meats.Count == 0 || meats[0].parent == null) continue;
                var meat = meats[0];
                var go = new GameObject("RM meat rope " + k + " (model)");
                go.transform.SetParent(meat.parent, false);
                go.AddComponent<MeshFilter>();
                var mr = go.AddComponent<MeshRenderer>();
                if (rope != null) mr.sharedMaterial = rope;
                go.AddComponent<MeatLineRope>().Configure(k, meat);
            }
        };

        // One line's rope (see above). Runs after the tiger has placed the meat it holds (TigerMotion, 1090; at 200 the rope
        // came a frame behind it, 12-22).
        [DefaultExecutionOrder(1095)]
        public sealed class MeatLineRope : MonoBehaviour
        {
            const float Radius = .035f, Step = .2f, Lift = .03f;
            const int Sides = 6;
            // Where the rope is tied, in the lump stand's frame (the model's: Blender x, y, z -> x, z, y): under the lashing
            // on the bone toward the winch, under the ham's rope ring toward the rail.
            static readonly Vector3 TieWinch = new Vector3(.41f, -.07f, 0f), TieRail = new Vector3(0f, -.27f, 0f);
            // How far along the ground the rope climbs to each tie (or further, to a high one), and comes across to one off its line.
            const float RiseWinch = 1.1f, RiseRail = .5f, SideWay = 3f;

            int line;
            Transform meat, stand;
            Mesh mesh;
            MeshRenderer view;
            Vector3[] ground, centres, verts, normals;
            float[] outs;                 // metres out along the line at each ring (its lump at the rail: 0)
            float lastOff;
            Vector4 st = new Vector4(1f, 1f, 0f, 0f);
            MaterialPropertyBlock block;

            public void Configure(int k, Transform lump)
            {
                line = k;
                meat = lump;
                float rTop = T.WinchR - .6f, rEnd = T.RailR + .45f;
                int n = Mathf.CeilToInt((rTop - rEnd) / Step) + 1;
                ground = new Vector3[n];
                centres = new Vector3[n];
                outs = new float[n];
                var along = new float[n];
                for (int i = 0; i < n; i++)
                {
                    float r = Mathf.Lerp(rTop, rEnd, i / (float)(n - 1));
                    outs[i] = T.LineOut(k, r);
                    ground[i] = T.LineGround(k, r, Lift);
                    if (i > 0) along[i] = along[i - 1] + (ground[i] - ground[i - 1]).magnitude;
                }
                verts = new Vector3[n * (Sides + 1)];
                normals = new Vector3[verts.Length];
                var uv = new Vector2[verts.Length];
                var tris = new List<int>((n - 1) * Sides * 6);
                for (int i = 0; i < n; i++)
                    for (int j = 0; j <= Sides; j++)
                        uv[i * (Sides + 1) + j] = new Vector2(along[i], 2f * Mathf.PI * Radius * j / Sides);
                for (int i = 0; i < n - 1; i++)
                    for (int j = 0; j < Sides; j++)
                    {
                        int a = i * (Sides + 1) + j, b = a + 1, c = a + Sides + 1, e = c + 1;
                        tris.Add(a); tris.Add(b); tris.Add(c);     // Cross(b - a, c - a) points out of the rope
                        tris.Add(b); tris.Add(e); tris.Add(c);
                    }
                mesh = new Mesh { name = "RM meat rope " + k };
                mesh.MarkDynamic();
                Array.Copy(ground, centres, n);
                Rings();
                mesh.vertices = verts;
                mesh.normals = normals;
                mesh.uv = uv;
                mesh.SetTriangles(tris, 0);
                var bounds = new Bounds(ground[0], Vector3.zero);
                foreach (var p in ground) bounds.Encapsulate(p);
                bounds.Expand(2f);
                mesh.bounds = bounds;
                GetComponent<MeshFilter>().sharedMesh = mesh;
                view = GetComponent<MeshRenderer>();
                if (view.sharedMaterial != null && view.sharedMaterial.HasProperty("_BaseMap_ST"))
                    st = view.sharedMaterial.GetVector("_BaseMap_ST");
                block = new MaterialPropertyBlock();
            }

            void LateUpdate()
            {
                if (mesh == null || meat == null) return;
                Array.Copy(ground, centres, ground.Length);
                if (meat.gameObject.activeInHierarchy)
                {
                    if (stand == null) stand = meat.Find("RM meat stand " + line);
                    var host = transform.parent;
                    var tie = stand != null ? stand : meat;
                    Vector3 w = host.InverseTransformPoint(tie.TransformPoint(TieWinch)), r = host.InverseTransformPoint(tie.TransformPoint(TieRail));
                    T.OnLine(line, w, out float wOut, out float wSide);
                    T.OnLine(line, r, out float rOut, out float rSide);
                    float from = Mathf.Max(wOut, rOut), to = Mathf.Min(wOut, rOut);       // (carried round, its bone may lie across or away)
                    float riseW = Mathf.Max(RiseWinch, 1.3f * (w.y - T.OnGround(w).y)), riseR = Mathf.Max(RiseRail, .8f * (r.y - T.OnGround(r).y));
                    int knot = 0;                 // the rope's ring nearest the tie
                    for (int i = 0; i < outs.Length; i++)
                    {
                        float o = outs[i];
                        if (Mathf.Abs(o - from) < Mathf.Abs(outs[knot] - from)) knot = i;
                        if (o > from) centres[i] = Come(ground[i], o, w, wOut, wSide, o - from, riseW);
                        else if (o < to) centres[i] = Come(ground[i], o, r, rOut, rSide, to - o, riseR);
                        else centres[i] = Vector3.Lerp(r, w, (o - to) / Mathf.Max(1e-3f, from - to));
                    }
                    centres[knot] = w;            // tied there, not up to half a step short of it (12-22)
                    lastOff = T.OutOf(line, meat.localPosition);
                }
                Rings();
                mesh.vertices = verts;
                mesh.normals = normals;
                block.SetVector("_BaseMap_ST", new Vector4(st.x, st.y, st.z + lastOff * st.x, st.w));
                view.SetPropertyBlock(block);
            }

            // A ring `far` metres short of a tie: in the groove, over to the tie's side of it, up to it.
            Vector3 Come(Vector3 groove, float o, Vector3 tie, float tieOut, float tieSide, float far, float rise)
            {
                if (far >= SideWay && far >= rise) return groove;
                float up = Smooth(1f - far / rise), over = Smooth(1f - far / SideWay);
                Vector3 p = groove;
                if (Mathf.Abs(tieSide) > .01f) p = T.LineSpot(line, o, tieSide * over, Lift);
                Vector3 at = Vector3.Lerp(p, new Vector3(tie.x, p.y, tie.z), up * up);
                at.y = Mathf.Lerp(p.y, tie.y, up);
                return at;
            }

            static float Smooth(float s)
            {
                s = Mathf.Clamp01(s);
                return s * s * (3f - 2f * s);
            }

            void Rings()
            {
                int n = centres.Length;
                for (int i = 0; i < n; i++)
                {
                    Vector3 t = centres[Mathf.Max(i - 1, 0)] - centres[Mathf.Min(i + 1, n - 1)];
                    if (t.sqrMagnitude < 1e-10f) t = ground[Mathf.Max(i - 1, 0)] - ground[Mathf.Min(i + 1, n - 1)];
                    t.Normalize();
                    Vector3 side = Vector3.Cross(t, Vector3.up);
                    side = side.sqrMagnitude > 1e-8f ? side.normalized : Vector3.right;
                    Vector3 up = Vector3.Cross(side, t);
                    for (int j = 0; j <= Sides; j++)
                    {
                        float a = 2f * Mathf.PI * j / Sides;
                        Vector3 dir = side * Mathf.Cos(a) + up * Mathf.Sin(a);
                        verts[i * (Sides + 1) + j] = centres[i] + dir * Radius;
                        normals[i * (Sides + 1) + j] = dir;
                    }
                }
            }
        }
    }
}
