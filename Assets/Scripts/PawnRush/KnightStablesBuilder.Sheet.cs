using UnityEngine;
using Look = ChessFight.PawnRush.RoyalClockTowerLook;
using T = ChessFight.PawnRush.KnightStablesTimes;

namespace ChessFight.PawnRush
{
    // What the level-exact concept sheet (Docs/PawnRush/ConceptArt/KnightStablesExact, KSX_0 - 6) shows and the grey box
    // lacked (the user, 12-11: "이 시트를 기준으로 추가 할 부분은 추가 하고 ... 시트를 기준으로 레벨을 다듬어"). All of it is
    // pictures, named "KS sheet ...", with no collider: the way, its holds and its sizes stay the grey box's. The horses stay
    // real horses (the user: "말 같은 경우는 실제 말을 사용"); only ③'s training knights take the sheet's chess-knight shape
    // ("L자 전투말 광장 구간은 시트 처럼").
    public static partial class KnightStablesBuilder
    {
        static Material Sand => Arena.Lit("M_StablesRingSand", Arena.Hex("#E4CFA3"), 0f, .95f);

        // ③ the sheet's chess knight on its plinth (KSX_3): an iron band round the plinth's top, a turned wooden foot, a chest
        // curving up into the neck, the muzzle forward (south, the way it leaps), a forelock. The colliders stay the grey
        // box's neck and head; the foot and band keep inside KnNeckD + .45 so the ring a pawn rides on stays clear.
        static void ChessKnight(Transform root)
        {
            YardKit.Cylinder(root, "KS sheet knight band", V(0f, KnTop + .06f, 0f), Vector3.up, KnNeckD + .45f, .12f, Iron, YardKit.Solid.None);
            YardKit.Cylinder(root, "KS sheet knight foot", V(0f, KnTop + .27f, 0f), Vector3.up, KnNeckD + .3f, .3f, KnightWood, YardKit.Solid.None);
            Picture(root, "KS sheet knight chest", V(0f, KnTop + 1.05f, -.3f), V(.66f, 1.2f, .45f), KnightWood, Quaternion.Euler(-18f, 0f, 0f));
            Picture(root, "KS sheet knight muzzle", V(0f, KnTop + 1.88f, -1.12f), V(.5f, .42f, .5f), KnightWood);
            Picture(root, "KS sheet knight forelock", V(0f, KnTop + 2.5f, -.55f), V(.12f, .25f, .35f), Mane);
        }

        static void SheetDressing(CourseBuilder b)
        {
            var g = b.Group("KS sheet dressing");

            // The crenellated tops of the outer walls (KSX_0, KSX_1, KSX_3, KSX_5).
            Merlons(g, "KS sheet merlon", BarX0 + .5f, BarX1 - .5f, BarZ0 + Wall * .5f, BarEave, Wall, true);
            Merlons(g, "KS sheet merlon", BarZ0 + .5f, AisleZ1 - .5f, BarX0 + Wall * .5f, BarEave, Wall, false);
            Merlons(g, "KS sheet merlon", BarZ0 + .5f, BarZ1 - .5f, BarX1 - Wall * .5f, BarEave, Wall, false);
            Merlons(g, "KS sheet merlon", WingZ1 + .5f, YardZ1 - .5f, WestX0 - Wall * .5f, 5f, Wall, false);
            Merlons(g, "KS sheet merlon", TowerZ1 + .5f, YardZ1 - .5f, EastX1 + Wall * .5f, 5f, Wall, false);
            Merlons(g, "KS sheet merlon", WestX0, EastX1, YardZ1 + Wall * .5f, 5f, Wall, true);
            Merlons(g, "KS sheet merlon", TowerZ0 + .5f, TowerZ1 - .5f, TowerX0 + .15f, TowerY + Parapet, .3f, false);
            Merlons(g, "KS sheet merlon", TowerZ0 + .5f, TowerZ1 - .5f, TowerX1 - .15f, TowerY + Parapet, .3f, false);
            Merlons(g, "KS sheet merlon", TowerX0 + .5f, TackX0 - .5f, TowerZ0 + .15f, TowerY + Parapet, .3f, true);
            Merlons(g, "KS sheet merlon", TackX1 + .5f, TowerX1 - .5f, TowerZ0 + .15f, TowerY + Parapet, .3f, true);

            // ① the stall aisle (KSX_1): a hay rack on each stall's back wall, a banner at each end of the aisle.
            foreach (float x in new[] { -36.5f, -31f, -26f, -21f, -16f, -11f, -5.75f })
                HayRack(g, V(x, 1.7f, BarZ0 + Wall + .2f));
            foreach (float x in new[] { -29.5f, -26f, -21f, -16f, -11f, -6f, 0f })
                HayRack(g, V(x, 1.7f, BarZ1 - Wall - .2f));
            Banner(g, V(AisleEndX - .03f, 4.4f, (AisleZ0 + AisleZ1) * .5f), Vector3.left, 1.1f, 2f);
            Banner(g, V(BarX0 + Wall + .03f, 4.4f, (AisleZ0 + AisleZ1) * .5f), Vector3.right, 1.1f, 2f);

            // ③ the ring's sand (KSX_3) inside the fence on both banks, in 1 m strips that stop short of the ditch's sides.
            for (float x = RingX - RingR + .5f; x < RingX + RingR; x += 1f)
            {
                float s = Mathf.Sqrt(Mathf.Max(0f, RingR * RingR - Mathf.Pow(Mathf.Abs(x - RingX) + .5f, 2f)));
                float southLo = RingZ - s, southHi = DitchZ0 - .5f, northLo = DitchZ1 + .5f, northHi = RingZ + s;
                if (southHi > southLo) Picture(g, "KS sheet ring sand", V(x, .003f, (southLo + southHi) * .5f), V(1f, .006f, southHi - southLo), Sand);
                if (northHi > northLo) Picture(g, "KS sheet ring sand", V(x, .003f, (northLo + northHi) * .5f), V(1f, .006f, northHi - northLo), Sand);
            }

            // ④ the forge chimneys' stone caps and pots (KSX_4).
            foreach (float z in T.ChimneyZ)
            {
                Picture(g, "KS sheet chimney cap", V(ChimX, ChimTop + .12f, z), V(ChimW + .3f, .24f, ChimW + .3f), Look.NoClimb);
                YardKit.Cylinder(g, "KS sheet chimney pot", V(ChimX, ChimTop + .54f, z), Vector3.up, .5f, .6f, Soot, YardKit.Solid.None);
            }

            // ⑤ the harness rack over the tack wall (KSX_5): a beam on two posts standing on the parapet's ends, 2.1 m over the
            // tower's top so the pawns topping out walk under it, iron pegs along it.
            float rackY = TowerY + 2.1f, rackZ = TowerZ0 + .15f;
            foreach (float x in new[] { TackX0 - .25f, TackX1 + .25f })
                Picture(g, "KS sheet harness rack post", V(x, (TowerY + Parapet + rackY) * .5f, rackZ), V(.18f, rackY - TowerY - Parapet, .18f), Wood);
            Picture(g, "KS sheet harness rack beam", V((TackX0 + TackX1) * .5f, rackY, rackZ), V(TackX1 - TackX0 + .8f, .22f, .22f), Wood);
            for (float x = TackX0 + .5f; x < TackX1; x += 1f)
                Picture(g, "KS sheet harness rack peg", V(x, rackY - .2f, rackZ - .15f), V(.08f, .22f, .08f), Iron);

            // The yard's north end (only a fall from the bridge lands there) and the forecourt: banners on the walls, barrels
            // and crates against them (KSX_0, KSX_3), never on the way.
            foreach (float x in new[] { -32f, -22f, 22f, 32f })
                Banner(g, V(x, 3f, YardZ1 - .03f), Vector3.back, 1f, 1.8f);
            foreach (float z in new[] { 90f, 100f })
                Banner(g, V(WestX0 + .03f, 3f, z), Vector3.right, 1f, 1.8f);
            Barrel(g, V(-38.9f, 0f, 108.6f));
            Barrel(g, V(-38.9f, 0f, 109.6f));
            Barrel(g, V(-37.9f, 0f, 110.9f));
            Crate(g, V(-36.6f, 0f, 111.2f));
            Crate(g, V(38.8f, 0f, 110.9f));
            Barrel(g, V(37.6f, 0f, 111f));
            Barrel(g, V(-11.2f, 0f, 3.1f));
            Crate(g, V(11.2f, 0f, -.9f));
        }

        static void HayRack(Transform g, Vector3 at)
        {
            Picture(g, "KS sheet hay rack", at, V(1.4f, .7f, .35f), Wood);
            Picture(g, "KS sheet hay rack hay", at + V(0f, .45f, 0f), V(1.3f, .3f, .3f), Straw);
        }

        static void Barrel(Transform g, Vector3 foot)
        {
            YardKit.Cylinder(g, "KS sheet barrel", foot + V(0f, .5f, 0f), Vector3.up, .8f, 1f, Wood, YardKit.Solid.None);
            foreach (float y in new[] { .25f, .75f })
                YardKit.Cylinder(g, "KS sheet barrel band", foot + V(0f, y, 0f), Vector3.up, .84f, .07f, Iron, YardKit.Solid.None);
        }

        static void Crate(Transform g, Vector3 foot)
        {
            Picture(g, "KS sheet crate", foot + V(0f, .45f, 0f), V(.9f, .9f, .9f), Wood);
            Picture(g, "KS sheet crate band", foot + V(0f, .45f, 0f), V(.94f, .12f, .94f), Iron);
        }
    }
}
