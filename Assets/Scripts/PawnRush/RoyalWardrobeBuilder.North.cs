using UnityEngine;
using R = ChessFight.Network.RoyalWardrobeRules;
using Solid = ChessFight.PawnRush.YardKit.Solid;

namespace ChessFight.PawnRush
{
    // Acts 2 and 3 of the royal wardrobe (R967, design v0.2 7): the robe well, the Queen's music box, the pearl necklaces,
    // the wardrobe terraces and the mirror dais. THIS STAGE BUILDS THEIR FLOORS ONLY - the hat-box island (CP6), the west
    // landing (CP7) and its key bridge, the clasp landing (CP8), the terraces as solid steps (CP9, CP10) and the dais (CP11)
    // - so the hall reads as a whole and every checkpoint has its floor. Their machines (the robe rails and brushes, the comb
    // and its drum, the dancers, the flowing pearls, the wardrobes' ladders and roof doors, the garment racks) come with
    // their own acts and replace what stands here.
    public static partial class RoyalWardrobeBuilder
    {
        static void North(CourseBuilder b, WardrobeRound round)
        {
            float ground = F(R.Ground), half = F(R.TerraceHalf), foot = F(R.TerraceY0) - SlabDeep, top = F(R.ExitY), dais = F(R.DaisHalf);
            Slab(b, Names.Island, F(R.MidX0), F(R.MidX1), F(R.MidZ0), F(R.MidZ1), F(R.MidY));
            Slab(b, Names.WestLanding, F(R.WestX0), F(R.WestX1), F(R.WestZ0), F(R.WestZ1), ground);
            Slab(b, Names.WestLanding + " tongue", F(R.WestX1), F(R.WestTongueX1), F(R.WestTongueZ0), F(R.WestZ1), ground);
            Slab(b, "RW key bridge", F(R.KeyBridgeX0), F(R.KeyBridgeX1), F(R.WestZ1), F(R.KeyBridgeZ1), ground);
            Slab(b, Names.ClaspLanding, F(R.ClaspX0), F(R.ClaspX1), F(R.ClaspZ0), F(R.ClaspZ1), ground);

            // The terraces, solid for now: gallery k's block stands from the terraces' foot to its floor.
            for (int k = 0; k <= R.Storeys; k++)
                FloorNC(b, Names.Gallery(k), -half, half, foot, F(R.GalleryY(k)), F(R.GalleryZ0(k)), F(R.GalleryZ1(k)));
            // The clasp rest the necklaces end on, west of the lowest gallery.
            Slab(b, "RW clasp rest", -half - 3.4f, -half, F(R.GalleryZ0(0)), F(R.GalleryZ1(0)), F(R.GalleryY(0)));
            // The mirror dais on the top tier, walled where the tier is wider than the dais, and the door's posts.
            float dz0 = F(R.GalleryZ1(R.Storeys)), dz1 = F(R.DaisZ1);
            FloorNC(b, Names.Dais, -dais, dais, foot, top, dz0, dz1);
            Block(b, "RW dais wall W", -half, -dais, foot, top + 6f, dz0, dz1);
            Block(b, "RW dais wall E", dais, half, foot, top + 6f, dz0, dz1);
            // The three-leaf mirror on the west wall and the King's mannequin in the finished robe (pictures).
            for (int leaf = 0; leaf < 3; leaf++)
                Picture(b, "RW mirror leaf " + (leaf + 1), V(-dais, top + .4f, dz0 + 1f + leaf * 2.3f), V(-dais + .12f, top + 4.4f, dz0 + 2.9f + leaf * 2.3f));
            Figure(b.parent, "RW King's mannequin", V(dais - 2.1f, top, dz0 + 4.4f));
            Picture(b, "RW King's Door frame W", V(-F(R.DoorWide / 2) - .5f, top, dz1 - .4f), V(-F(R.DoorWide / 2), top + F(R.DoorTall), dz1));
            Picture(b, "RW King's Door frame E", V(F(R.DoorWide / 2), top, dz1 - .4f), V(F(R.DoorWide / 2) + .5f, top + F(R.DoorTall), dz1));
        }
    }
}
