using System;
using System.Collections.Generic;
using ChessFight.Gameplay;
using UnityEngine;
using R = ChessFight.Network.RoyalVaultRules;

namespace ChessFight.PawnRush
{
    // V0's test piece (seoungtest R963, PLAN.md 2: "금화 더미 한 줄") hung Models/V0Test/RvCoinRowW over the west lane's
    // stacks W1 - W4 here. V1 (rv-front, .Coins.cs, 11-30) now dresses every stack, so its hang is gone (it would draw the
    // row twice); Models/V0Test stays as V0's record. Shared hangs, if any, go in this file.
    //
    // Nothing under the way (the user, 11-30: "여기 밑에 구간은 오히려 삼각형만 키우고 실제로 플레이 하는데 필요 없으니까
    // 지워"): once every zone has dressed, the deep floor pictures rise to CutY - just under the pit's kill volume (KillY0)
    // and the deep vault's top (DressingTop), so a fall ends before it - and everything drawn wholly under CutY stops
    // drawing (the deep vault's pillars, piers, treasure, knights and banners), and anything drawn reaching down through
    // CutY - a hung model's column, a grey wall or pillar (the user, 11-30: "바닥 밑에 여기 벽이랑 다른 것들도 지워") -
    // ends at CutY: its triangles wholly under it go, its other points under it rise to it. Pictures only (the drawn mesh
    // is a copy; no collider, kill volume or rule moves); moving parts (an Obstacle above them) and cues and labels are
    // left whole.
    public sealed partial class RoyalVaultDressing
    {
        public static readonly float CutY = (float)R.DressingTop - 1f;
        const string DeepFloor = "RV deep floor";

        static readonly Action<RoyalVaultDressing> CutBelowTheWay = d => d.CutBelow();

        readonly Dictionary<(Mesh, Matrix4x4), Mesh> clipped = new Dictionary<(Mesh, Matrix4x4), Mesh>();
        float cutWorld;

        // CutY in the world: the section stands wherever the round put it (the earlier sections' exits lift it; no yaw).
        public float CutWorldY => transform.position.y + CutY;

        void OnDestroy()
        {
            foreach (var m in clipped.Values)
                if (m != null) Destroy(m);
            clipped.Clear();
        }

        void CutBelow()
        {
            cutWorld = CutWorldY;
            int floors = 0, hidden = 0, trimmed = 0;
            long trisBefore = 0, trisAfter = 0;
            foreach (var floor in FindAll(DeepFloor))
                if (floor.TryGetComponent<MeshRenderer>(out var fr) && fr.enabled)
                {
                    floor.position += Vector3.up * (cutWorld - fr.bounds.max.y);
                    floors++;
                }
            foreach (var mr in GetComponentsInChildren<MeshRenderer>(true))
            {
                if (!mr.enabled || mr.name == DeepFloor || Signal(mr.transform) || mr.GetComponentInParent<Obstacle>(true) != null) continue;
                if (!mr.TryGetComponent<MeshFilter>(out var mf) || mf.sharedMesh == null) continue;
                var b = mr.bounds;
                if (b.max.y < cutWorld) { mr.enabled = false; hidden++; continue; }
                if (b.min.y >= cutWorld) continue;
                var mesh = Clip(mf.sharedMesh, mr.transform.localToWorldMatrix, out int before, out int after);
                if (mesh == null) continue;
                mf.sharedMesh = mesh;
                trimmed++;
                trisBefore += before;
                trisAfter += after;
            }
            Debug.Log("[금고실 아래층 지우기] 바닥 " + floors + "장을 y " + CutY + "로 · 안 그리는 것 " + hidden + "개 · 아래를 자른 것 "
                      + trimmed + "개(삼각형 " + trisBefore.ToString("N0") + " → " + trisAfter.ToString("N0") + ")");
        }

        static bool Signal(Transform t)
        {
            for (; t != null; t = t.parent)
                if (IsSignal(t)) return true;
            return false;
        }

        // The mesh ending at CutY where it stands: without the triangles wholly under it, its other points under it raised
        // to it (a box or a column comes out shortened, a detailed model cut). null: nothing reaches under.
        Mesh Clip(Mesh source, Matrix4x4 toWorld, out int before, out int after)
        {
            before = after = 0;
            if (!source.isReadable) return null;
            if (clipped.TryGetValue((source, toWorld), out var done)) return done;
            var v = source.vertices;
            var y = new float[v.Length];
            var raised = (Vector3[])v.Clone();
            var toLocal = toWorld.inverse;
            bool moved = false;
            for (int i = 0; i < v.Length; i++)
            {
                var w = toWorld.MultiplyPoint3x4(v[i]);
                y[i] = w.y;
                if (w.y < cutWorld)
                {
                    w.y = cutWorld;
                    raised[i] = toLocal.MultiplyPoint3x4(w);
                    moved = true;
                }
            }
            var subs = new List<int[]>();
            for (int s = 0; s < source.subMeshCount; s++)
            {
                var t = source.GetTriangles(s);
                var keep = new List<int>(t.Length);
                for (int i = 0; i + 2 < t.Length; i += 3)
                    if (y[t[i]] >= cutWorld || y[t[i + 1]] >= cutWorld || y[t[i + 2]] >= cutWorld)
                    {
                        keep.Add(t[i]); keep.Add(t[i + 1]); keep.Add(t[i + 2]);
                    }
                before += t.Length / 3;
                after += keep.Count / 3;
                subs.Add(keep.ToArray());
            }
            if (after == before && !moved) { clipped[(source, toWorld)] = null; return null; }
            var mesh = Instantiate(source);
            mesh.name = source.name + " (cut)";
            mesh.vertices = raised;
            for (int s = 0; s < subs.Count; s++) mesh.SetTriangles(subs[s], s, false);
            mesh.RecalculateBounds();
            clipped[(source, toWorld)] = mesh;
            return mesh;
        }
    }
}
