using System;
using System.Collections.Generic;
using UnityEngine;

namespace ChessFight.PawnRush
{
    // K3, the north of the kitchen (rk-north, R1097, 2026-12-14; the user: "오키 유니티에 넣어", then "기둥 넣어"): the great
    // hearth with its spit racks and roasts ⑤, the pot stair and the serving gallery ⑥ with its lift, counter and exit arch,
    // the brick groin vault and its nine columns, the north wall and the north end of the west wall, and the kitchen's eleven
    // cooks (ArtSource/PawnRush/RoyalKitchenModels/rk_k3_*.py, lightened as rk_k3_*_lite.blend, written by rk_k3_export.py).
    // Static parts hang on the kitchen's frame. Each roast hangs on its own spit's pivot ("RK roast <n> front/back", in that
    // frame), so it swings with LooseRoasts; the grey roast, its pale strip and its spit stop drawing.
    // The columns and the vault are pictures only: the builder has no column, so nothing stands in the way where they stand
    // (the user chose to hang them, 12-14). The cooks are placeholders until the user's Tripo pieces (no far LOD).
    // Not covered: the hearth's fire and smoke pictures, the device hands of the pump hand, the choppers and the board
    // carriers (their devices paint them), the firewood (K2).
    public sealed partial class RoyalKitchenDressing
    {
        const string K3 = "K3";

        static readonly Hang[] K3Static =
        {
            new Hang { zone = K3, model = "K3_hearth", covers = new[]
            {
                "RK chimney breast (sooty, not held)", "RK hearth's east cheek", "RK mantel landing", "RK mantel piece*",
                "RK mantel west end", "RK spit notch",
            } },
            new Hang { zone = K3, model = "K3_serving", covers = new[]
            {
                "RK pot stair step*", "RK serving gallery*", "RK serving lift",
            } },
            new Hang { zone = K3, model = "K3_walls", covers = new[] { "RK north wall*" } },
            new Hang { zone = K3, model = "K3_vault" },
            new Hang { zone = K3, model = "K3_columns" },
            new Hang { zone = K3, model = "K3_cooks", covers = new[] { "RK cooks" } },
            // the grey roasts (every one of the ten): their bodies, pale strips and spits
            new Hang { zone = K3, model = null, under = "RK roasts", covers = new[] { "RK roast", "RK roast's pale side", "RK spit" } },
        };

        static readonly Hang[] K3Roasts = K3RoastHangs();

        static Hang[] K3RoastHangs()
        {
            var list = new List<Hang>();
            for (int gap = 1; gap <= RoyalKitchenTimes.RoastGapX0.Length; gap++)
                foreach (var lane in new[] { " front", " back" })
                    list.Add(new Hang { zone = K3, model = "K3_roast", on = "RK roast " + gap + lane });
            return list.ToArray();
        }

        // The basted roast: once the good one is crossed, LooseRoasts paints its grey body RoastBasted (it shines); the
        // roast model under the same pivot shows it by a warmer, brighter crust (only its roast material; twine and iron
        // stay). LooseRoasts is untouched: this reads its grey renderer's material.
        static readonly Action<RoyalKitchenDressing> K3RoastGloss = d =>
        {
            int n = 0;
            foreach (var pivot in d.FindAll("RK roasts"))
                for (int i = 0; i < pivot.childCount; i++)
                {
                    var spit = pivot.GetChild(i);
                    var body = spit.Find("RK roast");
                    var model = ModelOn(spit, "K3_roast");
                    if (body == null || model == null || !body.TryGetComponent<Renderer>(out var grey)) continue;
                    model.gameObject.AddComponent<K3RoastBasting>().Watch(grey);
                    n++;
                }
            Debug.Log("[왕궁 주방 입히기] K3 고기 모델 " + n + "개 · 버무림 표시 연결");
        };

        // On a roast model's pivot: tints its roast material (and its far half's) while the grey body wears another
        // material than the one it had at the start.
        sealed class K3RoastBasting : MonoBehaviour
        {
            static readonly int BaseColor = Shader.PropertyToID("_BaseColor");
            static readonly Color Basted = new Color(1.22f, 1.06f, .9f, 1f);

            Renderer grey;
            Material rest;
            bool basted;
            MaterialPropertyBlock block;

            public void Watch(Renderer greyBody)
            {
                grey = greyBody;
                rest = greyBody.sharedMaterial;
                block = new MaterialPropertyBlock();
            }

            void LateUpdate()
            {
                if (grey == null) return;
                bool now = grey.sharedMaterial != rest;
                // the far half comes a frame or two after the dressing: look again now and then while basted
                if (now != basted || (now && Time.frameCount % 30 == 0)) Paint(now);
                basted = now;
            }

            void Paint(bool on)
            {
                foreach (var r in GetComponentsInChildren<Renderer>(true))
                {
                    var mats = r.sharedMaterials;
                    for (int k = 0; k < mats.Length; k++)
                    {
                        if (mats[k] == null || !mats[k].name.StartsWith("RK_Roast", StringComparison.Ordinal)) continue;
                        r.GetPropertyBlock(block, k);
                        if (on) block.SetColor(BaseColor, Basted);
                        else block.Clear();
                        r.SetPropertyBlock(block, k);
                    }
                }
            }
        }
    }
}
