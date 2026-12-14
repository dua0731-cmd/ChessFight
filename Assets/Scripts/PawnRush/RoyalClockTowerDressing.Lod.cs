using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace ChessFight.PawnRush
{
    // The clock tower's far LOD and small-part cull (R1098, 2026-12-14; the user: "모델이 바뀌지 않는 선에 경량화 진행해주고
    // LOD 적용 시켜", "유니티에 조립해 느려지지 않게"). The kitchen's (RoyalKitchenDressing.Lod.cs, R1097) unchanged:
    //  - far halves: a hung model with a Resources/RoyalClockTower/Models/<zone>/LOD/<model>_LOD1 (ct_lighten.py lite: its
    //    objects of 1,500+ triangles at half the triangles, same names, places and slots; ct_kit.export writes it next to
    //    the model) gets, on each of those objects, a LOD group: the object itself while it is big on screen, its half
    //    beyond about LodSwitch metres times the LOD bias, and nothing once it is smaller than CullBelow;
    //  - small far parts: every other part of a hung model gets a one-level group culled under CullBelow (two frames after
    //    the dressing, so models other partials make after it are in it too; parts already in a LOD group are left).
    // Pictures only: a half hangs under its object, so it moves with a moving model (the pendulum, drums, hammers, the hand);
    // colliders, walking faces and pivots are the builder's and untouched.
    public partial class RoyalClockTowerDressing
    {
        // Off: every model drawn whole (a switch for comparing).
        public static bool LodOn = true;
        // A part switches to its half when it is this far, at LOD bias 1 (PC quality: bias 2, so about 40 m).
        public static float LodSwitch = 20f;
        // The part's height on screen (as a share of the screen's) under which it is not drawn, before the LOD bias
        // (PC: 2, so .03 is about 1.5 % - 16 pixels of a 1080 screen).
        public static float CullBelow = .03f;
        const float LodFov = 60f;

        public readonly List<LODGroup> Lods = new List<LODGroup>();
        public readonly List<LODGroup> Culls = new List<LODGroup>();

        static readonly Action<RoyalClockTowerDressing> FarHalves = d => { if (LodOn) d.AttachLods(); };
        static readonly Action<RoyalClockTowerDressing> SmallFarCulled = d => { if (CullBelow > 0f) d.StartCoroutine(d.CullSmallFar()); };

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
                        near += Triangles(view);
                        far += Triangles(r);
                        parts++;
                    }
                    // what is left of the LOD1 copy (parts not used, emptied nodes) goes
                    foreach (var r in farView.GetComponentsInChildren<Renderer>(true))
                        if (r != null && !r.enabled) DestroyImmediate(r.gameObject);
                    if (farView != null && farView.GetComponentInChildren<Renderer>(true) == null) DestroyImmediate(farView);
                }
            }
            Debug.Log("[왕실 시계탑 입히기] 먼 거리 LOD: 부품 " + parts + "개, 삼각형 " + near.ToString("N0") + " → " + far.ToString("N0")
                      + " (배율 1에서 " + LodSwitch.ToString("0") + " m · 지금 배율 " + QualitySettings.lodBias.ToString("0.##")
                      + " → 약 " + (LodSwitch * QualitySettings.lodBias).ToString("0") + " m 넘어서)");
        }

        IEnumerator CullSmallFar()
        {
            yield return null;
            yield return null;
            int n = 0;
            foreach (var r in GetComponentsInChildren<Renderer>(true))
            {
                if (r is ParticleSystemRenderer || r.GetComponentInParent<LODGroup>(true) != null) continue;
                if (!InModel(r.transform)) continue;
                var group = r.gameObject.AddComponent<LODGroup>();
                group.SetLODs(new[] { new LOD(CullBelow, new[] { r }) });
                group.RecalculateBounds();
                Culls.Add(group);
                n++;
            }
            Debug.Log("[왕실 시계탑 입히기] 멀리서 작은 부품은 안 그림: " + n + "개 (화면 높이 " + (CullBelow * 100f / Mathf.Max(QualitySettings.lodBias, .01f)).ToString("0.#") + "% 미만)");
        }

        // Takes the one-level cull groups off every part under root (for a LOD group made after them).
        public void Uncull(Transform root)
        {
            for (int i = Culls.Count - 1; i >= 0; i--)
            {
                var g = Culls[i];
                if (g == null) { Culls.RemoveAt(i); continue; }
                if (!g.transform.IsChildOf(root)) continue;
                Culls.RemoveAt(i);
                Destroy(g);
            }
        }

        static bool InModel(Transform t)
        {
            for (var p = t; p != null; p = p.parent)
                if (p.name.EndsWith(" (model)", StringComparison.Ordinal)) return true;
            return false;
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
