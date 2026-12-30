using System;
using System.Collections.Generic;
using UnityEngine;

namespace ChessFight.PawnRush
{
    // The knight stables' far LOD (R1072, 12-13; the user: "경량화 ... LOD 진행해줘"). The portrait gallery's way
    // (PortraitGalleryDressing.Lod.cs): a placed model with a Resources/KnightStables/Models/<zone>/<asset>/LOD/<asset>_LOD1
    // (ArtSource/PawnRush/KnightStables/Rules/ks_lod.py: the same object names, places and material slots, its big pieces at
    // half the triangles, the loose straws out) gets, on each of its parts, a LOD group: the part itself while it is big on
    // screen, its far view beyond about LodSwitch metres (times the LOD bias; a big model only once its nearest side is that
    // far), nothing once it is smaller than CullBelow of the screen's height.
    // Pictures only: the far view hangs under its part, so it moves with a riding part (a bale on its column, a lid, a
    // neck), and it joins that part's rider, so whatever hides the part (a hay column gone, a warning showing) hides it too.
    // Colliders, judgment and pivots are the builder's and untouched. Models ks_lod.py skips (rigged people, swaying cloth)
    // have no LOD1 file, so nothing here changes them.
    public sealed partial class KnightStablesDressing
    {
        // Off: every model drawn whole (a switch for comparing: Tools/Run-KnightStables.ps1 -NoLod, Unity's -ksNoLod).
        public static bool LodOn = true;
        // A part switches to its far view when it is this far, at LOD bias 1.
        public static float LodSwitch = 20f;
        // ... and draws nothing below this share of the screen's height.
        public static float CullBelow = .015f;
        const float LodFov = 60f;
        const string LodFolder = "/LOD/";

        public int LodParts { get; private set; }

        static bool NoLodArg()
        {
            if (!ChessFight.Network.TestSwitch.Allowed(Debug.isDebugBuild)) return false;   // R1226
            foreach (var a in Environment.GetCommandLineArgs())
                if (string.Equals(a, "-ksNoLod", StringComparison.OrdinalIgnoreCase)) return true;
            return false;
        }

        void AttachLods(List<(string key, Transform root)> placed)
        {
            if (!LodOn || NoLodArg()) { Debug.Log("[나이트 마구간 입히기] 먼 거리 LOD 끔"); return; }
            var halves = new Dictionary<string, GameObject>();
            var byPart = new Dictionary<Transform, Rider>();
            foreach (var r in riders) if (r.part != null) byPart[r.part] = r;
            var block = new MaterialPropertyBlock();
            long near = 0, far = 0;
            foreach (var (key, root) in placed)
            {
                if (root == null || riggedRoots.Contains(root) || key.StartsWith("@", StringComparison.Ordinal)) continue;   // a horse with bones: no far view
                string asset = key.Substring(key.LastIndexOf('/') + 1);
                if (!halves.TryGetValue(key, out var half))
                {
                    halves[key] = half = Resources.Load<GameObject>(ModelFolder + key + LodFolder + asset + "_LOD1");
                }
                if (half == null) continue;
                // a one-object FBX comes in as its root, named for its file: the model's root is <asset>, its far view's
                // <asset>_LOD1; the objects of a bigger one keep their own names in both
                var model = root.childCount > 0 ? root.GetChild(0) : null;
                var views = new Dictionary<string, Renderer>();
                var twice = new HashSet<string>();
                foreach (var r in root.GetComponentsInChildren<Renderer>(true))
                {
                    string n = r.transform == model ? asset : r.name;
                    if (!views.ContainsKey(n)) views[n] = r; else twice.Add(n);
                }
                var farView = Instantiate(half, root, false);
                farView.name = half.name;
                foreach (var c in farView.GetComponentsInChildren<Collider>(true)) Unmake(c);
                var used = new List<(Renderer r, Renderer view)>();
                foreach (var r in farView.GetComponentsInChildren<Renderer>(true))
                {
                    string n = r.gameObject == farView ? asset : r.name;
                    if (twice.Contains(n) || !views.TryGetValue(n, out var view) || view.forceRenderingOff ||
                        view.GetComponent<LODGroup>() != null || !(view.TryGetComponent<MeshFilter>(out var vf) && vf.sharedMesh != null))
                    {
                        r.enabled = false;
                        continue;
                    }
                    r.sharedMaterials = view.sharedMaterials;
                    r.shadowCastingMode = view.shadowCastingMode;
                    r.receiveShadows = view.receiveShadows;
                    view.GetPropertyBlock(block);
                    if (!block.isEmpty) r.SetPropertyBlock(block);
                    r.transform.SetParent(view.transform, true);
                    used.Add((r, view));
                    var group = view.gameObject.AddComponent<LODGroup>();
                    group.SetLODs(new[] { new LOD(.5f, new[] { view }), new LOD(CullBelow, new[] { r }) });
                    group.RecalculateBounds();
                    // Unity weighs the group's local size by its largest scale; a big model (the loft's hay, a roof) keeps its
                    // near view until its nearest side, not its middle, is LodSwitch away
                    var s = view.transform.lossyScale;
                    float size = group.size * Mathf.Max(Mathf.Abs(s.x), Mathf.Abs(s.y), Mathf.Abs(s.z));
                    float height = size / (2f * (LodSwitch + size * .5f) * Mathf.Tan(LodFov * .5f * Mathf.Deg2Rad));
                    group.SetLODs(new[] { new LOD(Mathf.Clamp(height, CullBelow + .001f, .99f), new[] { view }),
                                          new LOD(CullBelow, new[] { r }) });
                    if (byPart.TryGetValue(view.transform, out var rider))
                    {
                        var list = new List<Renderer>(rider.renderers) { r };
                        rider.renderers = list.ToArray();
                    }
                    near += Triangles(vf.sharedMesh);
                    far += r.TryGetComponent<MeshFilter>(out var rf) ? Triangles(rf.sharedMesh) : 0;
                    LodParts++;
                }
                // what is left of the copy (objects not used, nodes emptied) goes; the far views take their parts' switch
                foreach (var (r, view) in used) r.enabled = view.enabled;
                var keep = new HashSet<Renderer>();
                foreach (var (r, _) in used) keep.Add(r);
                foreach (var r in farView.GetComponentsInChildren<Renderer>(true))
                    if (!keep.Contains(r) && r.gameObject != farView) Unmake(r.gameObject);
                bool any = false;
                foreach (var r in farView.GetComponentsInChildren<Renderer>(true)) any |= keep.Contains(r);
                if (!any) Unmake(farView);
            }
            Debug.Log("[나이트 마구간 입히기] 먼 거리 LOD: 부품 " + LodParts + "개, 삼각형 " + near.ToString("N0") + " → " + far.ToString("N0")
                      + " (배율 1에서 " + LodSwitch.ToString("0") + " m · 지금 배율 " + QualitySettings.lodBias.ToString("0.##")
                      + " → 약 " + (LodSwitch * QualitySettings.lodBias).ToString("0") + " m 넘어서)");
        }

        static void Unmake(UnityEngine.Object o)
        {
            if (Application.isPlaying) Destroy(o); else DestroyImmediate(o);
        }

        static long Triangles(Mesh m)
        {
            if (m == null) return 0;
            long n = 0;
            for (int i = 0; i < m.subMeshCount; i++) n += m.GetIndexCount(i) / 3;
            return n;
        }
    }
}
