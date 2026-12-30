using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace ChessFight.PawnRush
{
    // The alchemy lab's far models (R1122, 2026-12-29): a hung model with Resources/RoyalAlchemyLab/Models/<zone>/LOD/<model>_LOD1
    // (al_export.py: the same object names) gets a LOD group on each part - the part itself until the camera is about LodSwitch m
    // (the walls WallSwitch m) from its box, times the LOD bias, then its far model, nothing once it is smaller than
    // CullBelow. The metres are al_lod.py's, chosen by pictures. A far model hangs under its part, so it moves with it.
    public sealed partial class RoyalAlchemyLabDressing
    {
        // Off: every model drawn whole (a switch for comparing).
        public static bool LodOn = true;
        public static float LodSwitch = 20f, WallSwitch = 28f;
        // The part's height on screen under which it is not drawn, before the LOD bias.
        public static float CullBelow = .01f;
        const float LodFov = 60f;

        public readonly List<LODGroup> Lods = new List<LODGroup>();
        public bool LodDone { get; private set; }

        IEnumerator AttachLodsNextFrame()
        {
            yield return null;
            long near = 0, far = 0;
            foreach (var (pivot, zone, model, swap) in hung)
            {
                var half = Resources.Load<GameObject>(ModelFolder + zone + "/LOD/" + model + "_LOD1");
                if (half == null || pivot == null) continue;
                var views = new Dictionary<string, Renderer>();
                var parts = pivot.GetComponentsInChildren<Renderer>(true);
                foreach (var r in parts) views[r.name] = r;
                var copy = Instantiate(half, pivot, false);
                foreach (var c in copy.GetComponentsInChildren<Collider>(true)) Destroy(c);
                var halves = copy.GetComponentsInChildren<Renderer>(true);
                foreach (var r in halves)
                {
                    // an FBX of one object comes in as its root alone, named after the file
                    var view = halves.Length == 1 && parts.Length == 1 ? parts[0] : views.TryGetValue(r.name, out var v) ? v : null;
                    if (view == null || view.GetComponent<LODGroup>() != null) { r.enabled = false; continue; }
                    Paint(r, swap);
                    r.transform.SetParent(view.transform, true);
                    var group = view.gameObject.AddComponent<LODGroup>();
                    group.SetLODs(new[] { new LOD(.5f, new[] { view }), new LOD(CullBelow, new[] { r }) });
                    group.RecalculateBounds();
                    // Unity weighs the group's local size by its largest scale (FBX parts come in at 0.01 or 100), and measures
                    // from its middle: half a part's length more, so a pawn at the end of a long one still sees the near model.
                    var scale = view.transform.lossyScale;
                    float size = group.size * Mathf.Max(Mathf.Abs(scale.x), Mathf.Abs(scale.y), Mathf.Abs(scale.z));
                    float metres = (zone == "Hall" ? WallSwitch : LodSwitch) + size * .5f;
                    float height = size / (2f * metres * Mathf.Tan(LodFov * .5f * Mathf.Deg2Rad));
                    group.SetLODs(new[] { new LOD(Mathf.Clamp(height, CullBelow + .001f, .99f), new[] { view }), new LOD(CullBelow, new[] { r }) });
                    Lods.Add(group);
                    near += Triangles(view);
                    far += Triangles(r);
                }
                foreach (var r in copy.GetComponentsInChildren<Renderer>(true)) if (r != null && !r.enabled) DestroyImmediate(r.gameObject);
                if (copy != null && copy.GetComponentInChildren<Renderer>(true) == null) DestroyImmediate(copy);
            }
            LodDone = true;
            Debug.Log("[왕실 연금술실 입히기] 먼 모습: 부품 " + Lods.Count + "개, 삼각형 " + near.ToString("N0") + " → " + far.ToString("N0") + " (배율 1에서 부품 끝부터 " +
                      LodSwitch.ToString("0") + " m, 지금 배율 " + QualitySettings.lodBias.ToString("0.##") + ")");
        }

        static long Triangles(Renderer r)
        {
            var mf = r.GetComponent<MeshFilter>();
            var m = mf != null ? mf.sharedMesh : null;
            long n = 0;
            for (int i = 0; m != null && i < m.subMeshCount; i++) n += m.GetIndexCount(i) / 3;
            return n;
        }
    }
}
