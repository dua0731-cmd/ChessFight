using System;
using System.Collections.Generic;
using UnityEngine;
using R = ChessFight.Network.RoyalVaultRules;

namespace ChessFight.PawnRush
{
    // V8 the finale (rv-back, seoungtest, ArtSource/PawnRush/RoyalVaultModels/rv_v8_finale_model.py):
    //   RvFinale     (section frame) the door wall round the round bore with its gold frame ring, square frame, the door's
    //                hinge post and brackets (R1003), countdown lamp tubes and plate and the blank plaques behind the
    //                countdown numbers; the sill; the
    //                balcony's marble, parapets and crown medallion; the board's fixed ranks 1 and 8; the runout's marble,
    //                carpet and medallion; the user's Tripo "7" arch (one scale, 7.5) and its tied curtains.
    //   RvVaultDoor  (the "RV vault door" root's frame: on the hinge's axis at the floor, it swings with it) R1003's leaf
    //                (rv_vault_leaf_model.py: the bank vault's round door - the green plate, its gold rims, the plug and
    //                its bolt work behind, the hinge's knuckles, the handle wheel "RV9 door wheel" and the bolts "RV9 door bolt
    //                1".."10", which RoyalVaultShow turns and slides). The plate's and plug's colliders stay the builder's.
    //   RvBoardTile  (a tile root's frame: its bottom west edge, the hinge) one square, hung on all 48 "RV board tile a2"
    //                .. "h7"; the light squares ((file + rank) odd) are repainted white marble here.
    // Lamps, countdown numbers, rims ("Cue ...") and "Label 7" stay the builder's; Cover never touches them.
    //
    // The arch's columns stand inside the runout (the builder's piers are in the walls): the user (11-30, "모델에 맞춰서
    // 판정 추가") had a box collider added round each, here and not in the builder (PLAN 1-1) - so main's validation and
    // bots do not know of them. Measured on the model (rv_v8_finale.blend, "RV8 arch"): |x| 1.56..3.28, z ArchZ0 - 0.14
    // .. ArchZ0 + 1.50, straight from the floor to 4.75 m (the arch's curve starts there; over a pawn's head, no collider).
    public sealed partial class RoyalVaultDressing
    {
        const string FinaleZone = "Finale", BoardTileModel = "RvBoardTile";
        const float ArchColumnX0 = 1.56f, ArchColumnX1 = 3.28f, ArchColumnTall = 4.75f, ArchColumnZ0 = -.14f, ArchColumnZ1 = 1.50f;

        static readonly Hang[] Finale = FinaleHangs();

        static Hang[] FinaleHangs()
        {
            var list = new List<Hang>
            {
                new Hang
                {
                    zone = FinaleZone, model = "RvFinale",
                    covers = new[]
                    {
                        "RV door wall*", "RV doorway corner*", "RV door sill", "RV vault door frame", RoyalVaultBuilder.Names.VaultDoorHinge + "*",
                        "RV balcony", "RV balcony crown circle*", "RV rail balcony*",
                        RoyalVaultBuilder.Names.BoardRank(1), RoyalVaultBuilder.Names.BoardRank(R.BoardRanks),
                        RoyalVaultBuilder.Names.Runout, "RV runout carpet*", "RV arch*",
                    },
                },
                new Hang
                {
                    zone = FinaleZone, model = "RvVaultDoor", on = RoyalVaultBuilder.Names.VaultDoor, under = RoyalVaultBuilder.Names.VaultDoor,
                    covers = new[] { RoyalVaultBuilder.Names.VaultDoorDisc, RoyalVaultBuilder.Names.VaultDoorPlug, "RV vault door hub", "RV vault door wheel*", "RV vault door bolt",
                                     RoyalVaultBuilder.VaultDoorFace, RoyalVaultBuilder.VaultDoorKeeper, RoyalVaultBuilder.VaultDoorCam },
                },
            };
            for (int file = 1; file <= R.BoardFiles; file++)
                for (int rank = 1; rank <= R.BoardRanks; rank++)
                {
                    if (!R.BoardTileRank(rank)) continue;
                    string tile = RoyalVaultBuilder.Names.BoardTile(file, rank);
                    list.Add(new Hang { zone = FinaleZone, model = BoardTileModel, on = tile, under = tile, covers = new[] { RoyalVaultBuilder.Names.BoardTileBox } });
                }
            return list.ToArray();
        }

        // R2 (11-30): the door's middle and the "7" arch are the user's Tripo models in their own textures (slots the
        // library does not have): RV_VaultDoor and RV_Arch7 (rv_v8_unity_materials.py) beside the FBXs.
        static readonly Action<RoyalVaultDressing> FinaleTripoMaterials = d =>
        {
            var own = new Dictionary<string, Material>();
            foreach (var (slot, asset) in new[] { ("vault_door", "RV_VaultDoor"), ("arch7", "RV_Arch7") })
            {
                var m = Resources.Load<Material>(ModelFolder + FinaleZone + "/" + asset);
                if (m != null) own[slot] = m;
                else Debug.LogWarning("[금고실 입히기] 피날레 재질이 없습니다: " + asset);
            }
            if (own.Count == 0) return;
            var models = new List<Transform>();
            foreach (var host in d.FindAll(RoyalVaultBuilder.Names.VaultDoor))
                if (ModelOn(host, "RvVaultDoor") is Transform m) models.Add(m);
            if (ModelOn(d.transform, "RvFinale") is Transform f) models.Add(f);
            foreach (var model in models)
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
        };

        // The light squares white: the one tile FBX is green marble.
        static readonly Action<RoyalVaultDressing> FinaleLightTiles = d =>
        {
            var green = d.Library("RV | marble_green");
            var white = d.Library("RV | marble");
            if (green == null || white == null) return;
            for (int file = 1; file <= R.BoardFiles; file++)
                for (int rank = 1; rank <= R.BoardRanks; rank++)
                {
                    if (!R.BoardTileRank(rank) || (file + rank) % 2 == 0) continue;
                    foreach (var host in d.FindAll(RoyalVaultBuilder.Names.BoardTile(file, rank)))
                    {
                        var model = ModelOn(host, BoardTileModel);
                        if (model == null) continue;
                        foreach (var r in model.GetComponentsInChildren<Renderer>(true))
                        {
                            var mats = r.sharedMaterials;
                            for (int i = 0; i < mats.Length; i++)
                                if (mats[i] == green) mats[i] = white;
                            r.sharedMaterials = mats;
                        }
                    }
                }
        };

        // A box collider round each arch column: a copy of the builder's pier (its layer, physics material, NoClimb and
        // every other component kept) with no renderer, set round the column.
        static readonly Action<RoyalVaultDressing> FinaleArchColumns = d =>
        {
            var piers = d.FindAll("RV arch pier W");
            if (piers.Count == 0 || ModelOn(d.transform, "RvFinale") == null) return;   // no arch model: nothing stands there
            var pier = piers[0];
            float floor = (float)R.Finale, z0 = (float)R.ArchZ0 + ArchColumnZ0, z1 = (float)R.ArchZ0 + ArchColumnZ1;
            foreach (int side in new[] { -1, 1 })
            {
                var column = Instantiate(pier.gameObject, pier.parent, false);
                column.name = side < 0 ? "RV arch column W" : "RV arch column E";
                if (column.TryGetComponent<MeshRenderer>(out var mr)) Destroy(mr);
                if (column.TryGetComponent<MeshFilter>(out var mf)) Destroy(mf);
                for (int i = column.transform.childCount - 1; i >= 0; i--) Destroy(column.transform.GetChild(i).gameObject);
                var t = column.transform;
                t.localRotation = Quaternion.identity;
                t.localPosition = new Vector3(side * (ArchColumnX0 + ArchColumnX1) * .5f, floor + ArchColumnTall * .5f, (z0 + z1) * .5f);
                t.localScale = new Vector3(ArchColumnX1 - ArchColumnX0, ArchColumnTall, z1 - z0);
            }
        };
    }
}
