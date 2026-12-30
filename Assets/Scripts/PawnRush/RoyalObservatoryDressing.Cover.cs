using System;
using UnityEngine;

namespace ChessFight.PawnRush
{
    // The telescope's cover and its seven star pads (R1233, TelescopeCover) have no Blender models yet: their simple shapes
    // wear the observatory's own materials, so they do not stand on the marble stage in the graybox's colours.
    public sealed partial class RoyalObservatoryDressing
    {
        static readonly Action<RoyalObservatoryDressing> CoverMaterials = dressing =>
        {
            var cover = dressing.GetComponentInChildren<TelescopeCover>(true);
            if (cover == null) return;
            Material gold = Load("RO_Gold"), navy = Load("RO_NavyEnamel"), black = Load("RO_BlackEnamel"), marble = Load("RO_Marble");
            foreach (var r in cover.GetComponentsInChildren<Renderer>(true))
            {
                string n = r.name;
                // (white while unread, black once it proved false: told apart from across the stage)
                if (n == "Pad plate") Wear(r, marble);
                else if (n == "Cover lid") Wear(r, navy);
                else if (n == "Cover lamp") Wear(r, black);
                else if (n == "Gold" || n.EndsWith(" gold", StringComparison.Ordinal)) Wear(r, gold);
            }
            cover.Dress(marble, black);
        };

        static Material Load(string name) => Resources.Load<Material>(MaterialFolder + name);

        static void Wear(Renderer r, Material material)
        {
            if (material != null) r.sharedMaterial = material;
        }
    }
}
