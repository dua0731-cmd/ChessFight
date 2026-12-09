using UnityEngine;

namespace ChessFight.PawnRush
{
    // B5 the stage, the dessert buffet and the chocolate fountain (bh-hall session, seoungtest R838;
    // ArtSource/PawnRush/BanquetHall/bh_b5_stage_model.py, the shapes after the R836 sheets BH_A07 and BH_A08, put
    // together by bh_b5_assembly.py, written by bh_hall_export.py): the stage's walnut front and its top, the buffet's
    // marble top and skirts with two cake stands, the fountain's gold basins with the chocolate pouring down them, the
    // orchestra's figurines. Colliders, floors, the chocolate's motion and the ripples (ChocolateRipples) stay the
    // builder's. R1045 (the user 12-09: "커튼은 이제 의미 없으니 없애주고"): the curtain's pleats, its brass rail and
    // velvet pelmet (bh_curtain_pleat, bh_curtain_rail) and the two double basses (bh_double_basses) no longer hang -
    // their FBX stay in the library, unused - and bh_musicians' two bassists are hidden (NoBassists). The rostrum on
    // the stage's front is the builder's panelling and balustrades (BanquetPropShapes), dressed in PropMaterials.
    public sealed partial class GrandBanquetHallDressing
    {
        static readonly Hang[] StageHangs = StageList();

        // The four lamp globes (the dais's boarding lamps and the stage's alighting lamps - user 11-25: "등 유리구만
        // 바꿔"): still the builder's balls, lit and put out by their ClockLamp at the same moments, but drawn as glass -
        // out, a clear, faintly warm globe; lit, the builder's go-green glowing through the glass. Made from the
        // library's BH_Crystal (transparent); ClockLamp's two materials swapped (its fields, by reflection: it has no
        // setter of its own).
        static readonly System.Action<GrandBanquetHallDressing> LampGlobes = d =>
        {
            var crystal = Resources.Load<Material>(MaterialFolder + "BH_Crystal");
            var litField = typeof(ClockLamp).GetField("lit", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
            var unlitField = typeof(ClockLamp).GetField("unlit", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
            if (crystal == null || litField == null || unlitField == null) return;
            var off = new Material(crystal) { name = "BH lamp globe (out)" };
            off.color = new Color(.96f, .92f, .82f, .42f);
            var on = new Material(crystal) { name = "BH lamp globe (lit)" };
            on.color = new Color(.62f, 1f, .72f, .75f);
            on.EnableKeyword("_EMISSION");
            on.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            if (on.HasProperty("_EmissionColor")) on.SetColor("_EmissionColor", new Color(.49f, 1f, .6f) * 2.4f);
            d.ownedMaterials.Add(off); d.ownedMaterials.Add(on);
            int n = 0;
            foreach (var name in new[] { "BH boarding lamp globe", "BH alighting lamp globe" })
                foreach (var t in d.FindAll(name))
                {
                    if (!t.TryGetComponent<ClockLamp>(out var lamp)) continue;
                    litField.SetValue(lamp, on);
                    unlitField.SetValue(lamp, off);
                    n++;
                }
            if (n > 0) Debug.Log("[대연회장 입히기] 등 유리구 " + n + "개");
        };

        // The stage's show (R845, BanquetStageShow.cs; since R1045 without the curtain): the stage lights and the
        // violinists playing. R845 too: the chocolate fountain's show (BanquetFountainShow.cs: streams from the crown, drops, rings across the
        // pools, the chocolate's surface sliding) - pictures only, the tiers' pull and colliders as built.
        static readonly System.Action<GrandBanquetHallDressing> StageShow = d =>
        {
            MoveViolinists(d);
            d.gameObject.AddComponent<BanquetStageShow>().Configure(d);
            d.gameObject.AddComponent<BanquetFountainShow>().Configure(d);
        };

        // R1045: bh_musicians draws the violinists where the builder's grey ones stood until R1045
        // (GrandBanquetHallBuilder.ViolinistsDrawn), in the way of the relief's stage stairs. Each figurine (every
        // LOD, found by where it is drawn) is moved to the builder's place for it (Violinists) - before the stage's show
        // takes their places to play from.
        static void MoveViolinists(GrandBanquetHallDressing d)
        {
            var model = ModelOn(d.transform, "bh_musicians");
            if (model == null) return;
            var from = GrandBanquetHallBuilder.ViolinistsDrawn;
            var to = GrandBanquetHallBuilder.Violinists;
            // which piece goes where, all found before any is moved (a piece under another that moves goes with it)
            var moves = new System.Collections.Generic.List<(Transform piece, Vector3 by)>();
            foreach (var r in model.GetComponentsInChildren<MeshRenderer>(true))
            {
                if (!r.name.StartsWith("BH violinist", System.StringComparison.Ordinal)) continue;
                var at = d.transform.InverseTransformPoint(r.bounds.center);
                for (int i = 0; i < from.Length && i < to.Length; i++)
                {
                    if (new Vector2(at.x - from[i].x, at.z - from[i].y).sqrMagnitude > 1.2f * 1.2f) continue;
                    var by = to[i] - from[i];
                    if (by.sqrMagnitude > 1e-6f) moves.Add((r.transform, d.transform.TransformVector(new Vector3(by.x, 0f, by.y))));
                    break;
                }
            }
            int n = 0;
            foreach (var m in moves)
            {
                bool carried = false;
                foreach (var o in moves)
                    if (o.piece != m.piece && m.piece.IsChildOf(o.piece)) { carried = true; break; }
                if (carried) continue;
                m.piece.position += m.by;
                n++;
            }
            if (n > 0) Debug.Log("[대연회장 입히기] 바이올린 연주자 " + n + "개(LOD) 옮김");
        }

        // R1045: the double basses went with the curtain, and their players with them - bh_musicians still holds the two
        // bassists in the pit (every LOD); hidden here.
        static readonly System.Action<GrandBanquetHallDressing> NoBassists = d =>
        {
            var model = ModelOn(d.transform, "bh_musicians");
            if (model == null) return;
            int n = 0;
            foreach (var t in model.GetComponentsInChildren<Transform>(true))
            {
                if (!t.name.StartsWith("BH bassist", System.StringComparison.Ordinal) || !t.gameObject.activeSelf) continue;
                t.gameObject.SetActive(false);
                n++;
            }
            if (n > 0) Debug.Log("[대연회장 입히기] 콘트라베이스 연주자 " + n + "개 숨김");
        };

        static Hang[] StageList()
        {
            var list = new System.Collections.Generic.List<Hang>
            {
                new Hang { zone = "Stage", model = "bh_stage", covers = new[] { "BH stage" } },
                new Hang { zone = "Stage", model = "bh_buffet", covers = new[] { "BH dessert buffet", "BH strawberry" } },
                // the orchestra (user 11-25: the grey cylinders left): bh-path's figurines - its bassists hidden (NoBassists)
                new Hang { zone = "Stage", model = "bh_musicians", covers = new[] { "BH musician", "BH musician head" } },
                new Hang
                {
                    zone = "Stage", model = "bh_fountain",
                    covers = new[] { "BH fountain bowl", "BH chocolate tier 1", "BH chocolate tier 2", "BH chocolate tier 3",
                                     "BH fountain crown", "BH fountain finial" },
                },
            };
            // the alighting lamps' posts at the stage's front (user 11-25: "여기 광등도 모델링 해"): walnut and gold on
            // each lamp's root; the globe stays the builder's (it lights as a queen comes to stand, ClockLamp)
            foreach (string side in new[] { "S", "N" })
                list.Add(new Hang { zone = "Stage", model = "bh_alighting_post", on = "BH alighting lamp " + side,
                                    under = "BH alighting lamp " + side, covers = new[] { "BH alighting post" } });
            return list.ToArray();
        }
    }
}
