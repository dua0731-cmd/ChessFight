using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace ChessFight.PawnRush
{
    // G9 (pg-floor 2026-12-13; the user: "조명 하니까 프레임이 확 줄었어 이 pc로 프레임 25이상은 나와야 해"): the hall is one
    // straight 160 m room, so from the foyer nearly all its 3.9 M triangles are in view at once. Each hung model's part
    // gets a LOD group with one level that is culled when the part is small on screen - a crate, a bracket, a ladder far
    // down the hall - drawn neither in the picture nor in the shadow map. Only the picture: colliders and walking faces stay.
    // Two frames after the dressing, so the models other partials make (people, eye portraits) are in it too, and a part
    // .Lod.cs (pg-air, the user "LOD 넣어") already put in a LOD group of its own is left to that group (its last level
    // is culled the same way). A step that makes a LOD group later still calls Uncull(root) first.
    public partial class PortraitGalleryDressing
    {
        // The part's height on screen (as a share of the screen's) under which it is not drawn, before the quality level's
        // LOD bias (PC: 2, so .03 is about 1.5 % - 16 pixels of a 1080 screen).
        public static float CullBelow = .03f;

        public readonly List<LODGroup> Culls = new List<LODGroup>();

        static readonly Action<PortraitGalleryDressing> SmallFarCulled = d => { if (CullBelow > 0f) d.StartCoroutine(d.CullSmallFar()); };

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
            Debug.Log("[초상화 회랑 입히기] 멀리서 작은 부품은 안 그림: " + n + "개 (화면 높이 " + (CullBelow * 100f / Mathf.Max(QualitySettings.lodBias, .01f)).ToString("0.#") + "% 미만)");
        }

        // Takes this file's one-level groups off every part under root (for a LOD group made after them).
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
    }
}
