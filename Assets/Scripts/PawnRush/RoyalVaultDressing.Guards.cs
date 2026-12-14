using System;
using System.Collections.Generic;
using UnityEngine;
using R = ChessFight.Network.RoyalVaultRules;

namespace ChessFight.PawnRush
{
    // V2 the coin field's six guards and their ledges (rv-front, seoungtest; ArtSource/PawnRush/RoyalVaultModels/
    // rv_v2_guards_model.py -> rv_v2_export.py, rv_v2_unity_materials.py; sheet RV_A03).
    //   Models/Guards/rv_guard_body_white | _black   on each "RV guard n" (its feet; white the west wall's 1-3, black the
    //                                                east's 4-6): base, bell, leather belt and collar; covers the figure's
    //                                                base, ring, body and collar.
    //   Models/Guards/rv_guard_aim_white | _black    on each "RV guard n aim" (it turns with it): the head and the user's gun
    //                                                (its muzzle on the Rules' muzzle, GuardBarrel ahead of the shoulder);
    //                                                covers the head, hat, hat peak, musket and stock.
    //   Models/Guards/rv_guard_ledges                section frame: the six ledges and their corbels (covered; the ledge's
    //                                                collider stays).
    // The guards wear three materials of their own, not the library's (Resources/RoyalVault/Models/Guards: the gun's own
    // texture, red and brown leather): GuardMaterials puts them on the slots the base Paint leaves alone. The sheet's guard
    // has no hat (11-30 "경비병도 시트랑 똑같이 해줘"), so the lamp the builder sets on the hat's front ("Cue guard n lamp", a
    // cue: never covered) moves onto the forehead - only where it is drawn; its colour stays VaultGuards'.
    public sealed partial class RoyalVaultDressing
    {
        static readonly Hang[] Guards = GuardsHangs();

        static Hang[] GuardsHangs()
        {
            var list = new List<Hang>();
            for (int g = 0; g < R.GuardCount; g++)
            {
                string colour = R.GuardSide(g) == R.SideWest ? "white" : "black";
                string figure = "RV guard " + (g + 1), aim = figure + " aim";
                list.Add(new Hang
                {
                    zone = "Guards", model = "rv_guard_body_" + colour, on = figure, under = figure,
                    covers = new[] { figure + " base", figure + " ring", figure + " body", figure + " collar" },
                });
                list.Add(new Hang
                {
                    zone = "Guards", model = "rv_guard_aim_" + colour, on = aim, under = aim,
                    covers = new[] { figure + " head", figure + " hat*", figure + " musket", figure + " stock" },
                });
            }
            list.Add(new Hang { zone = "Guards", model = "rv_guard_ledges", covers = new[] { "RV guard ledge*" } });
            return list.ToArray();
        }

        // The lamp's place on the forehead in its aim's frame (the head's middle is GuardHeadOver over the shoulder, its
        // radius a quarter metre): 30 degrees up from straight ahead, just proud of the surface.
        static readonly Vector3 GuardLampOnHead = new Vector3(0f, .43f, .24f);

        static readonly Action<RoyalVaultDressing> GuardsAfter = d =>
        {
            // the guards' own materials, by the FBX slot name the base Paint does not know
            var own = new Dictionary<string, Material>();
            foreach (var (slot, asset) in new[] { ("guard_gun", "RV_GuardGun"), ("leather_red", "RV_GuardLeatherRed"), ("leather_brown", "RV_GuardLeatherBrown") })
            {
                var m = Resources.Load<Material>(ModelFolder + "Guards/" + asset);
                if (m != null) own[slot] = m;
                else Debug.LogWarning("[금고실 입히기] 경비병 재질이 없습니다: " + asset);
            }
            int painted = 0, lamps = 0;
            foreach (var r in d.GetComponentsInChildren<Renderer>(true))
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
                if (changed) { r.sharedMaterials = mats; painted++; }
            }
            for (int g = 0; g < R.GuardCount; g++)
                foreach (var lamp in d.FindAll("Cue guard " + (g + 1) + " lamp"))
                {
                    lamp.localPosition = GuardLampOnHead;
                    lamps++;
                }
            Debug.Log("[금고실 입히기] 경비병 재질 " + painted + "개 · 이마 등 " + lamps + "개");
        };
    }
}
