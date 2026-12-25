using UnityEngine;

namespace ChessFight.PawnRush
{
    // R1027: the props GrandBanquetHallBuilder makes in code (BanquetPropShapes - no FBX: their shapes come from the
    // builder's numbers) drawn in the library's materials by their parts once the hall is dressed: the queens' gold
    // collars, the timpani and the timpanist, the dais's walnut screens and the china cabinet at the gallery's east end,
    // and (R1045) the rostrum on the stage's front: its walnut deck, panelled faces and gilt balustrades.
    // And bh_buffet's north cake stand set down at the buffet's south-west corner: the relief's buffet gangway comes
    // onto the buffet where it stood, and the buffet's checkpoint spots are by it.
    public sealed partial class GrandBanquetHallDressing
    {
        static readonly System.Action<GrandBanquetHallDressing> PropMaterials = d =>
        {
            int n = 0;
            void Dress(string name, params string[] assets)
            {
                var mats = new Material[assets.Length];
                for (int i = 0; i < assets.Length; i++)
                {
                    mats[i] = Resources.Load<Material>(MaterialFolder + assets[i]);
                    if (mats[i] == null) return;   // the library is missing a material: keep the grey box's
                }
                foreach (var t in d.FindAll(name))
                    if (t.TryGetComponent<MeshRenderer>(out var r))
                    {
                        r.sharedMaterials = mats;
                        n++;
                    }
            }
            // the collar: gold, its cabochons emeralds (parts Gold, Skin, Silver, Velvet)
            Dress("BH queen collar look", "BH_Gold", "BH_Gold", "BH_Emerald", "BH_Velvet");
            // the kettledrums: gilt hoop, rods and stand, a calfskin head, a silver kettle, a velvet banner
            foreach (string side in new[] { "N", "S" })
            {
                Dress("BH timpano " + side + " drum", "BH_Gold", "BH_Linen", "BH_Silver", "BH_Velvet");
                Dress("BH timpano " + side + " stroke ring", "BH_Gold", "BH_Gold", "BH_Gold", "BH_Gold");
                Dress("BH timpanist arm " + side, "BH_Gold", "BH_Ebony", "BH_Ivory", "BH_Walnut");
            }
            // the timpanist (a black figurine, white shirt and gloves) and his podium
            Dress("BH timpanist", "BH_Gold", "BH_Ebony", "BH_Ivory", "BH_Walnut");
            Dress("BH timpanist podium", "BH_Gold", "BH_Ebony", "BH_Ivory", "BH_Walnut");
            // panelling: gilt frames, walnut, a marble cap (and the cabinet's plates), glass
            foreach (string name in new[] { "BH dais screen W look", "BH dais screen E look", "BH china cabinet look",
                                            "BH rostrum E look", "BH rostrum W look", "BH rostrum S look", "BH rostrum N look" })
                Dress(name, "BH_Gold", "BH_Walnut", "BH_Marble", "BH_Crystal");
            // R1045: the rostrum's deck (one part) and its balustrades (gilt balusters, walnut plinth and newels, a marble rail)
            Dress("BH rostrum deck", "BH_Walnut");
            foreach (string name in new[] { "BH rostrum rail look", "BH rostrum end rail look" })
                Dress(name, "BH_Gold", "BH_Walnut", "BH_Marble", "BH_Crystal");
            // R1176: the entrance, the girders and the organ (BanquetHallShapes), by the same parts
            foreach (string name in new[] { "BH landing look", "BH stair look", "BH step-off look", "BH way back head look", "BH way back look",
                                            "BH counter end look", "BH servery cabinet look", "BH landing rail W look", "BH landing rail NW look",
                                            "BH landing rail NE look", "BH stair rail W look", "BH stair rail E look", "BH step-off rail W look",
                                            "BH step-off rail N look", "BH servery rail W look", "BH girder look", "BH girder hanger look",
                                            "BH girder tie look", "BH girder post look", "BH organ case look", "BH organ post look" })
                Dress(name, "BH_Gold", "BH_Walnut", "BH_Marble", "BH_Crystal");
            if (n > 0) Debug.Log("[대연회장 입히기] 코드로 만든 소품 " + n + "개에 재질");
        };

        // bh_buffet's "BH cake stand 002" (every LOD) from the buffet's north-west corner to its south-west corner, beside
        // the other one (11.95 m south: z 3.0 - 4.9, clear of the fountain's bowl).
        static readonly System.Action<GrandBanquetHallDressing> CakeStand = d =>
        {
            const float south = 11.95f;
            var model = ModelOn(d.transform, "bh_buffet");
            if (model == null) return;
            int n = 0;
            foreach (var t in model.GetComponentsInChildren<Transform>(true))
            {
                if (!t.name.StartsWith("BH cake stand 002", System.StringComparison.Ordinal)) continue;
                t.position += d.transform.TransformVector(new Vector3(0f, 0f, -south));
                n++;
            }
            if (n > 0) Debug.Log("[대연회장 입히기] 케이크 받침 " + n + "개(LOD) 옮김");
        };
    }
}
