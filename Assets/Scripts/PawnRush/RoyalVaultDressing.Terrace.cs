using System;
using UnityEngine;

namespace ChessFight.PawnRush
{
    // V6 the terrace and the great scales (rv-middle, seoungtest; ArtSource/PawnRush/RoyalVaultModels/
    // rv_v6_terrace_model.py, rv_v6_pattern.py, sheet RV_A07).
    //   Models/Scales/rv_scale_pan         the pan near (LOD0): the dish and its relief - the closed crown, the scroll
    //                                       cartouche, the fleurs, the running band (under 6 cm: the deck is a floor) - and
    //                                       the lugs; hung on each "RV scale pan SW/SE/NW/NE" (VaultScalePan roots: it
    //                                       rides the pan), over the deck's and the hanger's grey pictures (the deck keeps
    //                                       its collider; "Cue scale pan rim" stays on top).
    //   Models/Scales/rv_scale_pan_far     the pan far (LOD1): the same dish plainer, its top one disc carrying the relief
    //                                       as a normal map (rv_scale_pan_top_normal, baked from LOD0) on the library gold.
    //   Models/Scales/rv_scale_pan_chains  the four chains, the bell and the hook's ring, at every distance.
    //   Models/Scales/rv_scale_yoke        the yoke in its own frame ("RV scales yoke", which VaultScales tilts).
    //   Models/Scales/rv_scale_post        the post with its base, collars and crown (section frame).
    //   Models/Scales/rv_terrace           the terrace's marble, its crown circle and rails (section frame).
    // PanLods (after dressing): a LODGroup on each pan root - the near model above PanNear of the screen's height, the far
    // one down to PanCull - and the far top's material made here (the slot is this zone's own, not the library's).
    public sealed partial class RoyalVaultDressing
    {
        // Models/Scales, not Models/Terrace: Terrace.meta came out empty (11-30) and the editor kept failing to load the
        // FBX under that path even after the meta was mended and the editor restarted, so the zone moved to a fresh folder.
        const string ScalesZone = "Scales";

        static readonly string[] PanNames ={ "RV scale pan SW", "RV scale pan SE", "RV scale pan NW", "RV scale pan NE" };

        static readonly Hang[] Terrace = TerraceHangs();

        static Hang[] TerraceHangs()
        {
            var list = new System.Collections.Generic.List<Hang>();
            foreach (var pan in PanNames)
            {
                var covers = new[] { RoyalVaultBuilder.Names.ScalePanDeck, pan + " *" };
                list.Add(new Hang { zone = ScalesZone, model = "rv_scale_pan", on = pan, under = pan, covers = covers });
                list.Add(new Hang { zone = ScalesZone, model = "rv_scale_pan_far", on = pan });
                list.Add(new Hang { zone = ScalesZone, model = "rv_scale_pan_chains", on = pan });
            }
            list.Add(new Hang
            {
                zone = ScalesZone, model = "rv_scale_yoke", on = RoyalVaultBuilder.Names.ScaleYoke, under = RoyalVaultBuilder.Names.ScaleYoke,
                covers = new[] { "RV scales yoke *" },
            });
            list.Add(new Hang { zone = ScalesZone, model = "rv_scale_post", covers = new[] { RoyalVaultBuilder.Names.ScalePost, "RV scales post *" } });
            list.Add(new Hang
            {
                zone = ScalesZone, model = "rv_terrace",
                covers = new[] { RoyalVaultBuilder.Names.Terrace, "RV terrace crown circle*", "RV rail terrace *" },   // circle*: its bezel, crown and points stand beside it (12-01)
            });
            return list.ToArray();
        }

        // Screen heights: the pans are 6.5 m across, so near from about 18 m, far to about 1.2 km (never culled in the hall).
        // 12-01 (the user: "멀리서 가까이 갈 때 너무 확 바뀜 수정해"): the swap was a cut at 0.45 (about 12 m) - the relief
        // popped in and out. Now it starts further off (0.3) and cross-fades (dithered, over the LODGroup's fade time; the
        // URP assets have LOD cross-fade on).
        const float PanNear = .3f, PanCull = .005f;

        static readonly Action<RoyalVaultDressing> PanLods = d => d.MakePanLods();

        void MakePanLods()
        {
            var normal = Resources.Load<Texture2D>(ModelFolder + ScalesZone + "/rv_scale_pan_top_normal");
            var gold = Resources.Load<Material>(MaterialFolder + "RV_Gold");
            Material top = null;
            if (gold != null)
            {
                top = new Material(gold) { name = "RV_ScalePanTop (runtime)" };
                // one disc, 0..1 UVs: the base map's tiling would stretch the gold tile, so plain gold, the relief's normal
                top.SetTexture("_BaseMap", Texture2D.whiteTexture);
                top.SetColor("_BaseColor", new Color(.765f, .584f, .239f));   // the library gold's mean (#C3953D)
                top.SetTextureScale("_BaseMap", Vector2.one);
                top.SetFloat("_Smoothness", .82f);
                if (normal != null)
                {
                    top.SetTexture("_BumpMap", normal);
                    top.SetFloat("_BumpScale", 1f);
                    top.EnableKeyword("_NORMALMAP");
                }
                else Debug.LogWarning("[금고실 입히기] 저울 접시 무늬 노멀 맵(rv_scale_pan_top_normal)이 없습니다");
            }
            int groups = 0;
            foreach (var name in PanNames)
                foreach (var host in FindAll(name))
                {
                    var near = ModelOn(host, "rv_scale_pan");
                    var far = ModelOn(host, "rv_scale_pan_far");
                    if (near == null || far == null) continue;
                    if (top != null)
                        foreach (var r in far.GetComponentsInChildren<Renderer>(true))
                        {
                            var mats = r.sharedMaterials;
                            for (int i = 0; i < mats.Length; i++)
                                if (mats[i] != null && mats[i].name.IndexOf("scale_pan_top", StringComparison.Ordinal) >= 0) mats[i] = top;
                            r.sharedMaterials = mats;
                        }
                    if (!host.TryGetComponent<LODGroup>(out var group)) group = host.gameObject.AddComponent<LODGroup>();
                    group.fadeMode = LODFadeMode.CrossFade;
                    group.animateCrossFading = true;
                    group.SetLODs(new[]
                    {
                        new LOD(PanNear, near.GetComponentsInChildren<Renderer>(true)),
                        new LOD(PanCull, far.GetComponentsInChildren<Renderer>(true)),
                    });
                    group.RecalculateBounds();
                    groups++;
                }
            Debug.Log("[금고실 입히기] 저울 접시 LOD " + groups + "개");
            if (groups == 0)
            {
                // what Resources sees in the folder, to tell a missing FBX from a missing pan
                var seen = new System.Text.StringBuilder();
                foreach (var o in Resources.LoadAll(ModelFolder + ScalesZone))
                    seen.Append(o.name).Append('(').Append(o.GetType().Name).Append(") ");
                Debug.LogWarning("[금고실 입히기] 저울 폴더 Resources: " + (seen.Length > 0 ? seen.ToString() : "비어 있음")
                                 + " · 접시 자리 " + FindAll(PanNames[0]).Count + "개");
            }
        }
    }
}
