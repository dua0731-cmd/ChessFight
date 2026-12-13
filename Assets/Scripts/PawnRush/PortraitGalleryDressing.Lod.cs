using System.Collections.Generic;
using UnityEngine;

namespace ChessFight.PawnRush
{
    // G9 far LOD (pg-air 2026-12-13; the user "LOD 넣어", the frame rate on this PC's Iris Xe after the lighting): a hung model
    // with a Resources/PortraitGallery/Models/<zone>/LOD/<model>_LOD1 (pg_lod.py: its big objects at half the triangles,
    // same names, places and slots) gets, on each of those objects, a LOD group: the object itself while it is big on
    // screen, its half beyond about LodSwitch metres times the LOD bias, and nothing once it is smaller than CullBelow (the
    // same cut PortraitGalleryDressing.Cull makes for the rest; Cull skips what is already in a LOD group, and runs a frame
    // later). The Royal Water Garden's way (RoyalWaterGardenBuilder.AttachLods, R816/R820).
    // Pictures only: the half hangs under its object, so it moves with a moving model (carried frames, door wings); colliders,
    // walking faces and pivots are the builder's and untouched. Models whose renderers a script switches or repaints one
    // by one (the G5 beam boards, the door bell) get no LOD1 file (pg_lod.py SKIP), so nothing here changes them.
    public partial class PortraitGalleryDressing
    {
        // Off: every model drawn whole (a switch for comparing; PortraitGalleryPlayShots -pgNoLod).
        public static bool LodOn = true;
        // A part switches to its half when it is this far, at LOD bias 1 (PC quality: bias 2, so about 40 m).
        public static float LodSwitch = 20f;
        const float LodFov = 60f;

        public readonly List<LODGroup> Lods = new List<LODGroup>();

        static readonly System.Action<PortraitGalleryDressing> FarHalves = d => { if (LodOn) d.AttachLods(); };

        void AttachLods()
        {
            var block = new MaterialPropertyBlock();
            var done = new HashSet<string>();
            int parts = 0;
            long near = 0, far = 0;
            foreach (var hang in AllHangs())
            {
                if (string.IsNullOrEmpty(hang.model) || !done.Add(hang.zone + "/" + hang.model)) continue;
                var half = Resources.Load<GameObject>(ModelFolder + hang.zone + "/LOD/" + hang.model + "_LOD1");
                if (half == null) continue;
                foreach (var pivot in FindAll(hang.model + " (model)"))
                {
                    var views = new Dictionary<string, Renderer>();
                    var twice = new HashSet<string>();
                    foreach (var r in pivot.GetComponentsInChildren<Renderer>(true))
                        if (!views.ContainsKey(r.name)) views[r.name] = r; else twice.Add(r.name);
                    var farView = Instantiate(half, pivot, false);
                    farView.name = hang.model + " LOD1";
                    foreach (var c in farView.GetComponentsInChildren<Collider>(true)) Destroy(c);
                    foreach (var r in farView.GetComponentsInChildren<Renderer>(true))
                    {
                        if (twice.Contains(r.name) || !views.TryGetValue(r.name, out var view) || !view.enabled ||
                            view.GetComponent<LODGroup>() != null)
                        {
                            r.enabled = false;
                            continue;
                        }
                        Paint(r);
                        r.shadowCastingMode = view.shadowCastingMode;
                        r.receiveShadows = view.receiveShadows;
                        view.GetPropertyBlock(block);          // the paint tags' colours (AfterPaintTags), if already set
                        if (!block.isEmpty) r.SetPropertyBlock(block);
                        r.transform.SetParent(view.transform, true);
                        var group = view.gameObject.AddComponent<LODGroup>();
                        group.SetLODs(new[] { new LOD(.5f, new[] { view }), new LOD(CullBelow, new[] { r }) });
                        group.RecalculateBounds();
                        // Unity weighs the group's local size by its largest scale (FBX parts come in at 0.01 or 100)
                        var scale = view.transform.lossyScale;
                        float size = group.size * Mathf.Max(Mathf.Abs(scale.x), Mathf.Abs(scale.y), Mathf.Abs(scale.z));
                        float height = size / (2f * LodSwitch * Mathf.Tan(LodFov * .5f * Mathf.Deg2Rad));
                        group.SetLODs(new[] { new LOD(Mathf.Clamp(height, CullBelow + .001f, .99f), new[] { view }),
                                              new LOD(CullBelow, new[] { r }) });
                        Lods.Add(group);
                        near += Triangles(view);
                        far += Triangles(r);
                        parts++;
                    }
                    // what is left of the LOD1 copy (parts not used, emptied nodes) goes
                    foreach (var r in farView.GetComponentsInChildren<Renderer>(true))
                        if (r != null && !r.enabled) DestroyImmediate(r.gameObject);
                    if (farView.GetComponentInChildren<Renderer>(true) == null) DestroyImmediate(farView);
                }
            }
            Debug.Log("[초상화 회랑 입히기] 먼 거리 LOD: 부품 " + parts + "개, 삼각형 " + near.ToString("N0") + " → " + far.ToString("N0")
                      + " (배율 1에서 " + LodSwitch.ToString("0") + " m · 지금 배율 " + QualitySettings.lodBias.ToString("0.##")
                      + " → 약 " + (LodSwitch * QualitySettings.lodBias).ToString("0") + " m 넘어서)");
        }

        static long Triangles(Renderer r)
        {
            var mf = r.GetComponent<MeshFilter>();
            var m = mf != null ? mf.sharedMesh : null;
            if (m == null) return 0;
            long n = 0;
            for (int i = 0; i < m.subMeshCount; i++) n += m.GetIndexCount(i) / 3;
            return n;
        }
    }
}
