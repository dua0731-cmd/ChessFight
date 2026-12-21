using System.Collections.Generic;
using UnityEngine;
using RC = ChessFight.Network.RoyalChapelRules;
using Solid = ChessFight.PawnRush.YardKit.Solid;

namespace ChessFight.PawnRush
{
    // ⓪ The west loft and ① the confessional screen (R1131): the loft's floor (12 m wide at the threshold, BalconyHalf on
    // from BalconyNarrowZ1) over a solid mass down to the nave, its balustrades, the screen across the hall at ScreenZ
    // with the three drums standing in it, and the porch behind the screen up to the chute's mouth.
    public static partial class RoyalChapelBuilder
    {
        static void Loft(CourseBuilder b)
        {
            float ground = F(RC.Ground), narrow = F(RC.BalconyNarrowHalf), turn = F(RC.BalconyNarrowZ1), wide = F(RC.BalconyHalf), z1 = F(RC.ChuteZ0);
            float rail = F(RC.RailThick), chute = F(RC.ChuteHalf), nave = F(RC.NaveY);
            Slab(b, Names.Loft, -narrow, narrow, 0f, turn, ground);
            Slab(b, Names.Loft + " wide", -wide, wide, turn, z1, ground);
            Block(b, "RC loft mass", -wide, wide, nave, ground - SlabDeep, 0f, z1);
            Rail(b, "RC loft rail W", -narrow, -narrow + rail, 0f, turn, ground);
            Rail(b, "RC loft rail E", narrow - rail, narrow, 0f, turn, ground);
            Rail(b, "RC loft rail SW", -wide, -narrow, turn, turn + rail, ground);
            Rail(b, "RC loft rail SE", narrow, wide, turn, turn + rail, ground);
            Rail(b, "RC loft rail W2", -wide, -wide + rail, turn, z1, ground);
            Rail(b, "RC loft rail E2", wide - rail, wide, turn, z1, ground);
            // The porch's north edge either side of the chute's mouth.
            Rail(b, "RC porch rail NW", -wide, -chute, z1 - rail, z1, ground);
            Rail(b, "RC porch rail NE", chute, wide, z1 - rail, z1, ground);
            Screen(b);
            for (int k = 0; k < RC.DrumCount; k++) Drum(b, k);
        }

        // The screen: never climbed, ScreenTall; beside the drums and between them up to the drums' tops, a lintel over
        // them; lattice pictures over the lintel's face (a confessional screen's grille).
        static void Screen(CourseBuilder b)
        {
            float z = F(RC.ScreenZ), t = F(RC.ScreenThick) * .5f, half = F(RC.HallHalf), tall = F(RC.ScreenTall), nave = F(RC.NaveY), ground = F(RC.Ground);
            float outR = F(RC.HousingOut), drumTop = ground + F(RC.DrumTall) + .2f;
            float west = F(RC.DrumX[0]) - outR, east = F(RC.DrumX[RC.DrumCount - 1]) + outR;
            Block(b, "RC screen W", -half, west + .02f, nave, tall, z - t, z + t);
            Block(b, "RC screen E", east - .02f, half, nave, tall, z - t, z + t);
            Block(b, "RC screen lintel", west, east, drumTop, tall, z - t, z + t);
            for (int k = 0; k + 1 < RC.DrumCount; k++)
                Block(b, "RC screen post " + k, F(RC.DrumX[k]) + outR - .05f, F(RC.DrumX[k + 1]) - outR + .05f, ground, drumTop, z - t, z + t);
            Lattice(b.parent, "RC screen grille", V((west + east) * .5f, (drumTop + tall) * .5f, z - t - .06f), V(east - west, tall - drumTop - .3f, .1f));
        }

        // Drum k: its root (ChapelDrum) at its middle on the loft's floor; the rotor (a kinematic body) with its floor disc,
        // its grid wall (an unseen solid and a lattice), its shell either side of the openings and the two cushions
        // (pictures); the static housing outside the shell east and west; its lamp on the lintel over its loft side.
        static void Drum(CourseBuilder b, int k)
        {
            float ground = F(RC.Ground), r = F(RC.DrumRadius), tall = F(RC.DrumTall), floorTop = F(RC.DrumFloorTop), shell = F(RC.DrumShellThick);
            float open = F(RC.DrumOpenHalf), grid = F(RC.DrumGridThick), house = F(RC.HousingHalf);
            var root = Root(b, Names.Drum(k), V(F(RC.DrumX[k]), ground, F(RC.ScreenZ)));
            var drum = root.gameObject.AddComponent<ChapelDrum>();
            var rotor = Body(root, Names.Drum(k) + " rotor");
            var floor = YardKit.Cylinder(rotor.transform, Names.Drum(k) + " floor", V(0f, floorTop * .5f, 0f), Vector3.up, 2f * r, floorTop, Grey, Solid.NoClimb);
            Walkable(floor);
            Unseen(Part(rotor.transform, Names.Drum(k) + " grid", V(0f, floorTop + tall * .5f, 0f), V(2f * r - .1f, tall, grid), Solid.NoClimb));
            Lattice(rotor.transform, Names.Drum(k) + " grille", V(0f, floorTop + tall * .5f, 0f), V(2f * r - .1f, tall, grid));
            var shells = new List<GameObject>();
            shells.AddRange(Arc(rotor.transform, Names.Drum(k) + " shell E", r, open, 180f - open, floorTop, tall, shell, Solid.NoClimb));
            shells.AddRange(Arc(rotor.transform, Names.Drum(k) + " shell W", r, 180f + open, 360f - open, floorTop, tall, shell, Solid.NoClimb));
            var looks = new List<ChessFight.Game.CameraSeeThrough>();
            foreach (var s in shells)
            {
                var see = s.AddComponent<ChessFight.Game.CameraSeeThrough>();
                looks.Add(see);
            }
            float cushionZ = grid * .5f + F(RC.CushionDeep) * .5f;
            foreach (int side in new[] { -1, 1 })
                Part(rotor.transform, Names.Drum(k) + " cushion", V(0f, floorTop + .06f, side * cushionZ), V(2f * F(RC.CushionHalf), .12f, F(RC.CushionDeep) - .1f), Solid.None);
            float mid = (F(RC.HousingIn) + F(RC.HousingOut)) * .5f, thick = F(RC.HousingOut) - F(RC.HousingIn);
            Arc(root, Names.Drum(k) + " housing E", mid, 90f - house, 90f + house, ground, tall + .2f, thick, Solid.NoClimb);
            Arc(root, Names.Drum(k) + " housing W", mid, 270f - house, 270f + house, ground, tall + .2f, thick, Solid.NoClimb);
            var toggle = root.gameObject.AddComponent<CameraSeeThroughToggle>();
            toggle.Configure(looks.ToArray());
            drum.Configure(rotor, toggle);
            Lamp(b.parent, "Cue drum " + k, V(F(RC.DrumX[k]), ground + tall + .75f, F(RC.ScreenZ) - F(RC.ScreenThick) * .5f - .3f), .45f, () => drum.Cue);
        }
    }
}
