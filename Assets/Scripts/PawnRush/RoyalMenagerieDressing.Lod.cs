using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace ChessFight.PawnRush
{
    // The menagerie's far halves (R1121 step 8, 2026-12-21: the user "Unity에 걸기" after "경량화 LOD먼저 해주고 전 후 사진
    // 비교해가면서 크게 달라진 점 없는데 까지"; ArtSource/PawnRush/RoyalMenagerieModels/PLAN.md 7-8). The kitchen's far halves
    // (RoyalKitchenDressing.Lod.cs): a hung model with Resources/RoyalMenagerie/Models/<zone>/LOD/<model>_LOD1 (rm_export.py:
    // the model cut in 16 m cells "<object> <i>_<j>", each cell of 1,500+ triangles with a half of the same name) gets, on
    // each such cell, a LOD group - the cell while it is big on screen, its half beyond about LodSwitch metres times the LOD
    // bias, nothing once it is smaller than CullBelow. Cells without a half are drawn whole. A frame after the dressing, so
    // the meat lumps (hung by an after-dressing action on the moving balls) are in it too; a half hangs under its cell, so it
    // moves with it. Pictures only.
    public sealed partial class RoyalMenagerieDressing
    {
        // Off: every model drawn whole (a switch for comparing).
        public static bool LodOn = true;
        // A cell switches to its half this far away at LOD bias 1 (PC quality: bias 2, so about 40 m; the halves were
        // checked against the whole at 32 m - stills/lighten/<zone>/lodnear_*.png).
        public static float LodSwitch = 20f;
        // The laid stone walls (rm_ashlar.py, 12-27) go over sooner: their 1 cm joints are under a pixel wide from about 15 m
        // on and broke up into white and dark dashes; their far mesh has the joints as soft bands instead.
        public static float WallSwitch = 8f;
        // The cell's height on screen under which it is not drawn, before the LOD bias.
        public static float CullBelow = .01f;
        const float LodFov = 60f;

        // Models hung outside AllHangs (by an after-dressing action) that have halves too.
        static readonly (string zone, string model)[] LodExtra = { ("Z1", "RM_Z1_Meat") };

        public readonly List<LODGroup> Lods = new List<LODGroup>();
        public long LodNear { get; private set; }
        public long LodFar { get; private set; }

        static readonly Action<RoyalMenagerieDressing> FarHalves = d => { if (LodOn) d.StartCoroutine(d.AttachLodsNextFrame()); };

        IEnumerator AttachLodsNextFrame()
        {
            yield return null;
            AttachLods();
        }

        IEnumerable<(string zone, string model)> LodModels()
        {
            var done = new HashSet<string>();
            foreach (var hang in AllHangs())
                if (!string.IsNullOrEmpty(hang.model) && done.Add(hang.zone + "/" + hang.model)) yield return (hang.zone, hang.model);
            foreach (var e in LodExtra)
                if (done.Add(e.zone + "/" + e.model)) yield return e;
        }

        void AttachLods()
        {
            var block = new MaterialPropertyBlock();
            int parts = 0;
            foreach (var (zone, model) in LodModels())
            {
                var half = Resources.Load<GameObject>(ModelFolder + zone + "/LOD/" + model + "_LOD1");
                if (half == null) continue;
                foreach (var pivot in FindAll(model + " (model)"))
                {
                    var views = new Dictionary<string, Renderer>();
                    var twice = new HashSet<string>();
                    foreach (var r in pivot.GetComponentsInChildren<Renderer>(true))
                        if (!views.ContainsKey(r.name)) views[r.name] = r; else twice.Add(r.name);
                    var farView = Instantiate(half, pivot, false);
                    farView.name = model + " LOD1";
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
                        view.GetPropertyBlock(block);
                        if (!block.isEmpty) r.SetPropertyBlock(block);
                        r.transform.SetParent(view.transform, true);
                        long halfTriangles = Triangles(r);
                        Renderer far = Ropes != null ? Ropes.Far(view, r) : r;       // the wall elephant's ropes bend from afar too (.WallRopes.cs)
                        var group = view.gameObject.AddComponent<LODGroup>();
                        group.SetLODs(new[] { new LOD(.5f, new[] { view }), new LOD(CullBelow, new[] { far }) });
                        group.RecalculateBounds();
                        // Unity weighs the group's local size by its largest scale (FBX parts come in at 0.01 or 100)
                        var scale = view.transform.lossyScale;
                        float size = group.size * Mathf.Max(Mathf.Abs(scale.x), Mathf.Abs(scale.y), Mathf.Abs(scale.z));
                        bool wall = view.name.Contains(" wall ");
                        float height = size / (2f * (wall ? WallSwitch : LodSwitch) * Mathf.Tan(LodFov * .5f * Mathf.Deg2Rad));
                        float cull = CullBelow;
                        if (wall && height > .99f)
                        {
                            // a height over 1 is cut to 1 (a 16 m cell would only go over at 26 m): the same with a smaller group
                            group.size *= .99f / height;
                            cull *= .99f / height;
                        }
                        group.SetLODs(new[] { new LOD(Mathf.Clamp(height, cull + .001f, .99f), new[] { view }),
                                              new LOD(cull, new[] { far }) });
                        Lods.Add(group);
                        LodNear += Triangles(view);
                        LodFar += halfTriangles;
                        parts++;
                    }
                    // what is left of the copy (parts with no cell to pair with) goes
                    foreach (var r in farView.GetComponentsInChildren<Renderer>(true))
                        if (r != null && !r.enabled) DestroyImmediate(r.gameObject);
                    if (farView != null && farView.GetComponentInChildren<Renderer>(true) == null) DestroyImmediate(farView);
                }
            }
            Debug.Log("[왕실 동물원 입히기] 먼 거리 LOD: 칸 " + parts + "개, 삼각형 " + LodNear.ToString("N0") + " → " + LodFar.ToString("N0")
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
