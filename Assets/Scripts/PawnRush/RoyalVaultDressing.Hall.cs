using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;

namespace ChessFight.PawnRush
{
    // V9 the hall's shell (rv-back, seoungtest, ArtSource/PawnRush/RoyalVaultModels/rv_v9_hall_model.py, R4 11-30: built
    // again from the wall sheet Docs/PawnRush/ConceptArt/R960_RoyalVaultAssets/AssetRefs/W2):
    //   RvHall           (section frame) the walls' faces from CutY up, the cream marble base, the navy panels with their
    //                    gold-framed recesses, the gold cornice on brackets, the upper walls' dark arched windows, the
    //                    navy ceilings with gold beams - the hall, the mint hall, the board's shaft and the runout;
    //                    the chessboard marble floors at CutY under the hall, the mint hall and the trap board.
    //   RvHallPilaster   the user's Tripo pilaster and arch (W2/ornament, "이거 두개만 줄게"), each its own FBX with
    //   RvHallArch       three LOD levels (an LODGroup a piece: only the near ones draw the full one), hung at the places
    //                    RvHallPlacements.txt lists ("<fbx> x y z yaw", section frame), in their own textures
    //                    (RV_HallPilaster, RV_HallArch: rv_v9_unity_materials.py). RvHallPilasterFlat is the pilaster
    //                    cut for the two sunk ones by the entry (each piece cut 1 cm inside the wall's outer face).
    //   RV9 niches       (in RvHall) the guard niches' sides and green marble backs, facing into the niches.
    // Seen from outside the hall every wall is a whole navy body (12-01, "밖에서 봤을 때 z-fighting도 전부 고쳐").
    // Pictures only: every wall keeps its collider; the pieces' colliders are taken off by HangOn.
    public sealed partial class RoyalVaultDressing
    {
        const string HallZone = "Hall";

        // The LOD heights (a piece's height on the screen): the full one while it is big, half from 30 %, a sketch from 8 %.
        static readonly float[] HallLods = { .3f, .08f, .005f };

        static readonly Hang[] Hall =
        {
            new Hang
            {
                zone = HallZone, model = "RvHall",
                covers = new[]
                {
                    "RV wall S-W", "RV wall S-E", "RV wall W", "RV wall E", "RV wall N-W", "RV wall N-E",
                    "RV entrance lintel", "RV mint lintel", "RV roof",
                    "RV mint wall W", "RV mint wall E", "RV mint roof",
                    "RV board wall W", "RV board wall E", "RV board roof",
                    "RV runout wall W", "RV runout wall E", "RV runout header", "RV runout roof",
                    // the lower storey's leftovers since CutBelow (12-01): its floors (RvHall lays a chessboard at CutY),
                    // the piers' and the deep pillars' 1 m stubs over it, the board shaft's north end (modelled)
                    "RV deep floor", "RV pier *", "RV deep pillar*", "RV deep banner", "RV board shaft N",
                },
            },
        };

        static readonly Action<RoyalVaultDressing> HallPieces = d =>
        {
            var list = Resources.Load<TextAsset>(ModelFolder + HallZone + "/RvHallPlacements");
            if (list == null) return;
            var fbx = new Dictionary<string, GameObject>();
            var own = new Dictionary<string, Material>();
            foreach (var (slot, asset) in new[] { ("hall_pilaster", "RV_HallPilaster"), ("hall_arch", "RV_HallArch") })
            {
                var m = Resources.Load<Material>(ModelFolder + HallZone + "/" + asset);
                if (m != null) own[slot] = m;
                else Debug.LogWarning("[금고실 입히기] 홀 재질이 없습니다: " + asset);
            }
            var root = new GameObject("RV hall pieces").transform;
            root.SetParent(d.transform, false);
            int hung = 0;
            foreach (var raw in list.text.Split('\n'))
            {
                var line = raw.Trim();
                if (line.Length == 0 || line[0] == '#') continue;
                var f = line.Split(' ');
                if (f.Length < 5) continue;
                if (!fbx.TryGetValue(f[0], out var prefab))
                    fbx[f[0]] = prefab = Resources.Load<GameObject>(ModelFolder + HallZone + "/" + f[0]);
                if (prefab == null) continue;
                float P(int i) => float.Parse(f[i], CultureInfo.InvariantCulture);
                var host = new GameObject(f[0] + " " + hung).transform;
                host.SetParent(root, false);
                host.localPosition = new Vector3(P(1), P(2), P(3));
                host.localRotation = Quaternion.Euler(0f, P(4), 0f);
                var model = d.HangOn(host, prefab);
                if (model == null) continue;
                hung++;
                foreach (var r in model.GetComponentsInChildren<Renderer>(true))
                {
                    var mats = r.sharedMaterials;
                    bool changed = false;
                    for (int i = 0; i < mats.Length; i++)
                    {
                        if (mats[i] == null) continue;
                        string n = mats[i].name.Replace(" (Instance)", "").Trim();
                        if (!n.StartsWith("RV", StringComparison.Ordinal)) continue;
                        string key = n.Substring(2).TrimStart(' ', '_', '|').Trim().ToLowerInvariant();
                        if (own.TryGetValue(key, out var m)) { mats[i] = m; changed = true; }
                    }
                    if (changed) r.sharedMaterials = mats;
                }
                var group = model.GetComponentInChildren<LODGroup>();
                if (group != null)
                {
                    var lods = group.GetLODs();
                    for (int i = 0; i < lods.Length && i < HallLods.Length; i++) lods[i].screenRelativeTransitionHeight = HallLods[i];
                    group.SetLODs(lods);
                }
            }
            Debug.Log("[금고실 입히기] 홀 기둥 · 아치 " + hung + "개");
        };
    }
}
