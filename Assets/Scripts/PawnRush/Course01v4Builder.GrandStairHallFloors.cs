using ChessFight.Game;
using UnityEngine;

namespace ChessFight.PawnRush
{
    public static partial class Course01v4Builder
    {
        // R358 (승규 11-04, floor options floor_marble_options_v38.py -> "A로 해주고 계단도 바꿔줘. 문양 의미도 모델 다체
        // 이음새 지워"): the hall's marble - its floors and the grand stair (GrandStairHallStair's "Marble") - in Calacatta
        // Oro (PR_VeinedMarble.shader: bold grey veins haloed in gold, fine veins, polished, drawn in world space so it
        // needs no UVs and never repeats), and the floors without their joints.
        const string FloorMarble = "PR_CalacattaOro";   // Assets/Art/PawnRushMap/Resources
        static Material hallMarble;

        static Material HallMarble()
        {
            if (hallMarble != null) return hallMarble;
            var shared = Resources.Load<Material>(FloorMarble);
            if (shared == null)
            {
                Debug.LogError("[대계단 홀] 대리석 재질(Resources/" + FloorMarble + ".mat)을 불러오지 못했습니다");
                return hallMarble = PieceFigure.Lit(new Color(.92f, .91f, .88f), .8f);
            }
            // R1191: a copy in which the sun, low through the great windows, no longer burns a white patch as wide as a pawn's
            // run into the landing and the dais (it took the veins and the crown inlaid there with it). CFGlare.hlsl.
            hallMarble = new Material(shared) { name = shared.name + " (hall)" };
            hallMarble.SetFloat("_Glare", 1.1f);
            return hallMarble;
        }

        // The dark stone let into those floors (the landing's borders, the dais's board and star), of the same kind: as plain
        // polished black it mirrored the sun as brightly as the white beside it, and the pattern went out in the glare.
        // Without its veins it is the gate's ebony: across squares as small as those one vein left three of them grey.
        static Material HallBlackMarble(bool veins = true)
        {
            var black = new Color(.055f, .05f, .06f);
            var white = HallMarble();
            if (!white.HasProperty("_Glare")) return PieceFigure.Lit(black, .8f);
            var m = new Material(white) { name = FloorMarble + (veins ? " (hall, black)" : " (hall, ebony)") };
            m.SetColor("_BaseColor", black);
            m.SetColor("_ShadeColor", new Color(.075f, .068f, .08f));
            m.SetColor("_VeinColor", new Color(.30f, .28f, .27f));
            m.SetColor("_GoldColor", new Color(.24f, .17f, .09f));
            m.SetColor("_FineColor", new Color(.17f, .16f, .16f));
            m.SetFloat("_VeinStrength", veins ? .4f : 0f);
            m.SetFloat("_GoldStrength", veins ? .3f : 0f);
            m.SetFloat("_FineStrength", veins ? .3f : 0f);
            m.SetFloat("_Glare", 1.6f);
            m.SetFloat("_Sheen", .05f);   // black shines as dimly under a vein as beside it
            return m;
        }

        // The gold let into them (the same borders, the star's bright halves, the crown): a metal as the walls' gilding is, but
        // that one, lying flat, went a neon yellow wherever the sun mirrored in it, the colour kept for the arrows that show
        // the way. As a stone of gold's colour it was a flat orange.
        static Material HallBrass()
        {
            var white = HallMarble();
            if (!white.HasProperty("_Glare")) return PalaceMaterial("Palace_Gold");
            var m = new Material(white) { name = FloorMarble + " (hall, brass)" };
            m.SetColor("_BaseColor", new Color(.84f, .65f, .34f));
            m.SetColor("_ShadeColor", new Color(.80f, .61f, .31f));
            m.SetFloat("_VeinStrength", 0f);
            m.SetFloat("_GoldStrength", 0f);
            m.SetFloat("_FineStrength", 0f);
            m.SetFloat("_Metallic", .85f);
            m.SetFloat("_Glossiness", .74f);
            m.SetFloat("_Glare", 1.05f);
            return m;
        }

        // The model's marble floors are 1 m slabs with 6 mm joints (and rings of curved slabs on the dais) laid on the
        // blockout box lowered by their 3 cm (floor_marble_v12.py). Without the joints: the slab meshes are switched
        // off and each box under them is drawn in the marble and raised the 3 cm back to the walked top (its collider,
        // the blockout's, is where it was). The middle landing's box stays: the grand stair's own model covers it (R350).
        const string SlabFloor = "__Marble_floor", UnderMarble = "(under marble)";
        const float SlabThick = .03f;

        static void SeamlessFloors(Transform model, Material marble)
        {
            int slabs = 0, boxes = 0;
            foreach (var t in model.GetComponentsInChildren<Transform>(true))
            {
                if (t.name.EndsWith(SlabFloor))
                {
                    t.gameObject.SetActive(false);
                    slabs++;
                }
                else if (t.name.Contains(UnderMarble) && !t.name.Contains("Middle_landing") && t.TryGetComponent<Renderer>(out var r))
                {
                    var slots = r.sharedMaterials;
                    for (int i = 0; i < slots.Length; i++) slots[i] = marble;
                    r.sharedMaterials = slots;
                    t.localPosition += Vector3.up * SlabThick;   // the pivot only turns about y: up is up
                    boxes++;
                }
            }
            Debug.Log("[대계단 홀] 대리석 바닥 이음새 없앰: 판석 모델 " + slabs + "개 끔, 아래 상자 " + boxes + "개를 대리석으로 3 cm 올림");
        }
    }
}
