using UnityEngine;
using R = ChessFight.Network.RoyalVaultRules;
using Solid = ChessFight.PawnRush.YardKit.Solid;

namespace ChessFight.PawnRush
{
    // The merge of fork 2 and the start of fork 3 (spec v3 2.10, c4, spec v5 4.1): the terrace (y Terrace, CP7), L-shaped - its
    // west part (x TerraceWestX0..TerraceX0, from V2's north edge) where the risky way drops off V2, its east part (x
    // TerraceX0..TerraceX1, from GalleryZ1) where the east gallery brings the safe way - and the scales-and-chest balcony
    // picture at its west end. Its north edge (TerraceZ1) is fork 3's and Act 3's to build: the launch lip, the cart docks
    // and the rails between them; nothing of the vault stands north of it here. R927 (v5 4): spec v3's level runout, arch and
    // exit (z 121..137) are gone - Act 3 builds the new ones at Finale past the board.
    public static partial class RoyalVaultBuilder
    {
        static void Terrace(CourseBuilder b)
        {
            float y = F(R.Terrace), rail = F(R.RailThick), x0 = F(R.TerraceX0), x1 = F(R.TerraceX1), z0 = F(R.TerraceZ0), z1 = F(R.TerraceZ1);
            float wx = F(R.TerraceWestX0), wz = F(R.TerraceWestZ0), gallery = F(R.Stair2X0), v2x0 = F(R.V2X0);
            Slab(b, Names.Terrace, x0, x1, z0, z1, y);
            Slab(b, Names.TerraceWest, wx, x0, wz, z1, y);
            // Rails just outside every edge over the pit (c4's L): the east part's south edge from the corner to the gallery's
            // mouth (meeting the gallery's west rail; the Rules' "x TerraceX0..Landing2X0" is spec v3's, when landing 2 reached
            // the terrace), the west part's east edge south of the east part, the west part's south edge west of V2 (V2's north
            // face, 2.5 m over the terrace, closes the rest of it, its rail east of the drop opening the Climb partial's), the
            // west edge, and the east edge against the hall wall. V1's and V2's east faces look over the pit, not the terrace.
            Rail(b, "RV rail terrace S", x0, gallery, z0 - rail, z0, y);
            Rail(b, "RV rail terrace notch", x0, x0 + rail, wz, z0, y);
            Rail(b, "RV rail terrace S-W", wx - rail, v2x0, wz - rail, wz, y);
            Rail(b, "RV rail terrace W", wx - rail, wx, wz, z1, y);
            Rail(b, "RV rail terrace E", x1, x1 + rail, z0, z1, y);
            SlotWall(b);
            TerraceBalcony(b);
        }

        // R927 (v5 B-G4): the hop slot's east mouth (x V1X1, z HopZ0..HopZ1, between V1 and V2) closed by a wall from the
        // terrace's underside to RoofHigh + RailTall - V2's east rail's height - with its ridge cap and nothing flat inside the
        // slot: spec v3's 1.2 m rail there had its top 0.8 m under V1's top, a ledge in the pit slot. (In c4 the slot's mouth
        // looks over the pit, not the terrace; the wall keeps the slot a clean pit all the same.)
        static void SlotWall(CourseBuilder b)
        {
            float x = F(R.V1X1), rail = F(R.RailThick), z0 = F(R.HopZ0), z1 = F(R.HopZ1), top = F(R.RoofHigh + R.RailTall);
            Block(b, Names.SlotWall, x, x + rail, F(R.Terrace) - SlabDeep, top, z0, z1);
            RailCap(b, Names.SlotWall, x, x + rail, top, z0, z1);
        }

        // The art's balcony at the terrace's west end (TerraceBalconyX0..X1, TerraceBalconyZ0..Z1): a dais, a pair of scales and
        // a treasure chest - pictures, clear of CP7's box and of fork 3's launch lip (ChandelierLipX0..X1) east of it. (Not the
        // CP9 balcony of Act 3, RoyalVaultRules.Balcony*.)
        static void TerraceBalcony(CourseBuilder b)
        {
            float x0 = F(R.TerraceBalconyX0), x1 = F(R.TerraceBalconyX1), z0 = F(R.TerraceBalconyZ0), z1 = F(R.TerraceBalconyZ1), y = F(R.Terrace);
            Picture(b, "RV balcony dais", V(x0, y, z0), V(x1, y + .05f, z1));
            var scales = V(x0 + (x1 - x0) * .35f, y, z0 + (z1 - z0) * .55f);
            Picture(b, "RV balcony scales", scales + V(-.3f, 0f, -.3f), scales + V(.3f, .2f, .3f));
            Picture(b, "RV balcony scales", scales + V(-.07f, .2f, -.07f), scales + V(.07f, 2f, .07f));
            Picture(b, "RV balcony scales", scales + V(-1.1f, 1.92f, -.05f), scales + V(1.1f, 2.02f, .05f));
            for (int s = -1; s <= 1; s += 2)
            {
                Picture(b, "RV balcony scales", scales + V(s * 1f - .02f, 1.3f, -.02f), scales + V(s * 1f + .02f, 1.92f, .02f));
                YardKit.Cylinder(b.parent, "RV balcony scales pan", scales + V(s * 1f, 1.28f, 0f), Vector3.up, .7f, .06f, RoyalVaultLook.Greybox, Solid.None);
            }
            var chest = V(x0 + (x1 - x0) * .7f, y, z0 + (z1 - z0) * .3f);
            Picture(b, "RV balcony chest", chest + V(-.7f, 0f, -.45f), chest + V(.7f, .8f, .45f));
            Picture(b, "RV balcony chest", chest + V(-.75f, .8f, -.5f), chest + V(.75f, 1f, .5f));
            Crown(b.parent, "RV balcony crown", chest + V(0f, 1f, 0f), .6f, true);
        }
    }
}
