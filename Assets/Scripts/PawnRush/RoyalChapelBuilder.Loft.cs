using System.Collections.Generic;
using UnityEngine;
using RC = ChessFight.Network.RoyalChapelRules;
using Solid = ChessFight.PawnRush.YardKit.Solid;

namespace ChessFight.PawnRush
{
    // ② The loft and the confessional screen (R1131; v3 12-23: behind the baptistery's door, LoftY up): the loft's room, the
    // screen across it at ScreenZ with the three drums standing in it, and the porch behind the screen up to the wax chute's
    // mouth, which turns to the north-west with it.
    public static partial class RoyalChapelBuilder
    {
        // Where the porch's own wall, along the chute's right side, meets the nave's east wall.
        static float PorchWallZ => F(RC.ChuteZ + RC.ChuteHalf * System.Math.Sqrt(2) - RC.NaveX1);

        static void Loft(CourseBuilder b)
        {
            float y = F(RC.LoftY), half = F(RC.LoftHalf), z0 = F(RC.RoomZ1), z1 = F(RC.PorchZ1), wall = F(RC.WallThick), top = F(RC.ShellTop), rail = F(RC.RailThick);
            float nave = F(RC.NaveY), mouth = F(RC.ChuteHalf), corner = F(RC.ChuteX) - mouth * Mathf.Sqrt(.5f), back = PorchBack;
            Slab(b, Names.Loft, -half, half, z0, z1, y);
            Block(b, "RC loft mass", -half, half, nave - SlabDeep, y - SlabDeep, z0 + wall, z1);
            Block(b, "RC loft wall W", -half - wall, -half, nave - SlabDeep, top, z0 + wall, z1);
            // The porch turned with the chute, a finger's breadth lower where it lies over the loft's floor.
            var c = Framed(b, "RC porch frame", RC.ChuteFrame);
            FloorNC(c, Names.Porch, -mouth, mouth, y - SlabDeep, y - .01f, back, 0f);
            Block(c, "RC porch mass", -mouth, mouth, nave - SlabDeep, y - SlabDeep, back, 0f);
            Block(b, "RC loft wall E", half, half + wall, nave - SlabDeep, top, z0 + wall, F(RC.ChuteZ + RC.ChuteHalf * System.Math.Sqrt(2)) - half + .3f);
            // Its right side: a wall as far as the nave's east wall, then a rail to the mouth.
            RC.ChuteFrame.From(RC.NaveX1, PorchWallZ, out _, out double on);
            Block(c, "RC porch wall", mouth, mouth + wall, nave - SlabDeep, top, back - .3f, F(on));
            Rail(c, "RC porch rail E", mouth - rail, mouth, F(on), 0f, y);
            Rail(b, "RC porch rail W", -half, corner, z1 - rail, z1, y);
            Screen(b);
            for (int k = 0; k < RC.DrumCount; k++) Drum(b, k);
        }

        // How far back along the chute's frame the turned porch reaches: past the corner of the loft's floor at its east wall.
        static float PorchBack
        {
            get
            {
                RC.ChuteFrame.From(RC.LoftHalf, RC.PorchZ1, out _, out double on);
                return F(on) - .1f;
            }
        }

        // The screen: never climbed, ScreenTall; beside the drums and between them up to the drums' tops, a lintel over
        // them; lattice pictures over the lintel's face (a confessional screen's grille).
        static void Screen(CourseBuilder b)
        {
            float z = F(RC.ScreenZ), t = F(RC.ScreenThick) * .5f, half = F(RC.LoftHalf), ground = F(RC.LoftY), tall = ground + F(RC.ScreenTall);
            float outR = F(RC.HousingOut), drumTop = ground + F(RC.DrumTall) + .2f;
            float west = F(RC.DrumX[0]) - outR, east = F(RC.DrumX[RC.DrumCount - 1]) + outR;
            Block(b, "RC screen W", -half, west + .02f, ground, tall, z - t, z + t);
            Block(b, "RC screen E", east - .02f, half, ground, tall, z - t, z + t);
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
            float ground = F(RC.LoftY), r = F(RC.DrumRadius), tall = F(RC.DrumTall), floorTop = F(RC.DrumFloorTop), shell = F(RC.DrumShellThick);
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
