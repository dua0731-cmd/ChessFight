using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace ChessFight.PawnRush
{
    // The jewel workshop's far halves (R1123, 2026-12-22). The menagerie's way (RoyalMenagerieDressing.Lod.cs): a hung model
    // with Resources/RoyalJewelWorkshop/Models/<zone>/LOD/<model>_LOD1 (jw_export.py far: the same object names) gets, on each
    // part that has a half, a LOD group - the part while it is big on screen, its half beyond about LodSwitch metres times
    // the LOD bias, nothing once it is smaller than CullBelow. Parts without a half are drawn whole. A frame after the
    // dressing; a half hangs under its part, so it moves with it (carts, stones, sieves). Pictures only.
    public sealed partial class RoyalJewelWorkshopDressing
    {
        // Off: every model drawn whole (a switch for comparing: Tools/Run-RoyalJewelWorkshop.ps1 -Shots -NoLod).
        public static bool LodOn = true;
        // A part switches to its half this far away at LOD bias 1 (the menagerie's 20 m; PC quality: bias 2, about 40 m).
        public static float LodSwitch = 20f;
        // The part's height on screen under which it is not drawn, before the LOD bias.
        public static float CullBelow = .01f;
        const float LodFov = 60f;

        public readonly List<LODGroup> Lods = new List<LODGroup>();
        public long LodNear { get; private set; }
        public long LodFar { get; private set; }

        static readonly Action<RoyalJewelWorkshopDressing> FarHalves = d => { if (LodOn) d.StartCoroutine(d.AttachLodsNextFrame()); else d.LowerCrane(); };

        IEnumerator AttachLodsNextFrame()
        {
            yield return null;
            AttachLods();
            LowerCrane();
        }

        IEnumerable<(string zone, string model)> LodModels()
        {
            var done = new HashSet<string>();
            foreach (var hang in AllHangs())
                if (!string.IsNullOrEmpty(hang.model) && done.Add(hang.zone + "/" + hang.model)) yield return (hang.zone, hang.model);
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
                    // an FBX of one object comes in as its root alone, named after the file
                    var halves = farView.GetComponentsInChildren<Renderer>(true);
                    if (halves.Length == 1 && views.Count == 1)
                        foreach (var only in views.Keys) halves[0].name = only;
                    foreach (var r in halves)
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
                        LodNear += Triangles(view);
                        LodFar += Triangles(r);
                        parts++;
                    }
                    // what is left of the copy (halves with no part to pair with) goes
                    foreach (var r in farView.GetComponentsInChildren<Renderer>(true))
                        if (r != null && !r.enabled) DestroyImmediate(r.gameObject);
                    if (farView != null && farView.GetComponentInChildren<Renderer>(true) == null) DestroyImmediate(farView);
                }
            }
            Debug.Log("[왕실 세공실 입히기] 먼 거리 LOD: 부품 " + parts + "개, 삼각형 " + LodNear.ToString("N0") + " → " + LodFar.ToString("N0")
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
