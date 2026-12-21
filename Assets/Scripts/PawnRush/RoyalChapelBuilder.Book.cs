using System.Collections.Generic;
using UnityEngine;
using RC = ChessFight.Network.RoyalChapelRules;
using Solid = ChessFight.PawnRush.YardKit.Solid;

namespace ChessFight.PawnRush
{
    // ④ The great book on the lectern (R1131): the deck runs on as its south page to the gutter (Organ builds that slab);
    // the gutter, open down to the choir floor; the north page and the exit platform GutterRise higher, with their
    // balustrades and the opening for the first belfry bridge; the lectern under it all and the spine down in the gutter
    // (pictures); the two leaves (ChapelLeaf), each a kinematic body hinged on the gutter's south lip, its clasp (a picture
    // on its south end) and its lamp.
    public static partial class RoyalChapelBuilder
    {
        static void Book(CourseBuilder b)
        {
            float half = F(RC.BookHalf), north = F(RC.NorthPageY), g0 = F(RC.GutterZ0), g1 = F(RC.GutterZ1), z1 = F(RC.PlatformZ1), rail = F(RC.RailThick), deep = F(RC.DeepY);
            float bridge = F(RC.BridgeHalf), south = F(RC.SouthPageY);
            Slab(b, Names.NorthPage, -half, half, g1, z1, north);
            Rail(b, "RC north page rail W", -half, -half + rail, g1, z1, north);
            Rail(b, "RC north page rail E", half - rail, half, g1, z1, north);
            Rail(b, "RC platform rail NW", -half + rail, -bridge - .2f, z1 - rail, z1, north);
            Rail(b, "RC platform rail NE", bridge + .2f, half - rail, z1 - rail, z1, north);
            // The lectern under the book, the spine down in the gutter, the pages' edges (pictures).
            Picture(b, "RC lectern", V(-3f, deep, F(RC.OrganBackZ) + 2f), V(3f, south - SlabDeep, z1 - 4f));
            YardKit.Cylinder(b.parent, "RC book spine", V(0f, south - 2.2f, (g0 + g1) * .5f), Vector3.right, 3f, half * 2f, Grey, Solid.None);
            foreach (int s in new[] { -1, 1 })
            {
                Picture(b, "RC page edge S", V(s < 0 ? -half - .25f : half, south - SlabDeep - .6f, F(RC.OrganBackZ)), V(s < 0 ? -half : half + .25f, south - .05f, g0));
                Picture(b, "RC page edge N", V(s < 0 ? -half - .25f : half, north - SlabDeep - .6f, g1), V(s < 0 ? -half : half + .25f, north - .05f, F(RC.BookZ1)));
            }
            for (int k = 0; k < RC.LeafCount; k++) Leaf(b, k);
        }

        // Leaf k: its root (ChapelLeaf) on the hinge's middle; the leaf (a kinematic body) lying along -z, its solid page and
        // its clasp; its lamp beside the clasp.
        static void Leaf(CourseBuilder b, int k)
        {
            float mid = F(RC.LeafMid(k)), wide = F(RC.LeafX1[k] - RC.LeafX0[k]), len = F(RC.LeafLong), thick = F(RC.LeafThick);
            var root = Root(b, Names.Leaf(k), V(mid, F(RC.HingeY), F(RC.GutterZ0)));
            var leaf = root.gameObject.AddComponent<ChapelLeaf>();
            var body = Body(root, Names.Leaf(k) + " body");
            var page = Part(body.transform, Names.Leaf(k) + " page", V(0f, 0f, -len * .5f), V(wide, thick, len), Solid.NoClimb);
            Walkable(page, true);
            // The page's lines and its gilt edge (pictures on its top).
            for (int i = 1; i < 6; i++)
                Part(body.transform, Names.Leaf(k) + " line", V(0f, thick * .5f + .01f, -len * i / 6f), V(wide - .8f, .02f, .06f), Solid.None);
            float clasp = F(RC.ClaspLong);
            Part(body.transform, Names.Leaf(k) + " clasp", V(0f, thick * .5f + .04f, -len + clasp * .5f), V(2f * F(RC.ClaspHalf), .08f, clasp), Solid.None);
            leaf.Configure(k, body, new[] { page.GetComponent<Collider>() });
            float side = k == 0 ? -1f : 1f;
            Lamp(b.parent, "Cue leaf " + k, V(mid + side * (wide * .5f - .4f), F(RC.SouthPageY) + 1.4f, F(RC.LeafZ0) + clasp * .5f), .4f, () => leaf.Cue);
        }
    }
}
