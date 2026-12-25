using System.Collections.Generic;
using UnityEngine;
using RC = ChessFight.Network.RoyalChapelRules;
using Solid = ChessFight.PawnRush.YardKit.Solid;

namespace ChessFight.PawnRush
{
    // ② The chapel's three doors and the porch behind them (R1186; v8 12-25: the three drums stand right behind the chapel's front, as
    // its doors: Facade in .Font.cs): the screen between the drums at ScreenZ, the porch behind it, LoftY up, to the wax chute's
    // mouth, which turns to the north-west with it; over each door the water works that turn it.
    public static partial class RoyalChapelBuilder
    {
        // Where the porch's own wall, along the chute's right side, meets the nave's east wall.
        static float PorchWallZ => F(RC.ChuteZ + RC.ChuteHalf * System.Math.Sqrt(2) - RC.NaveX1);

        static void Loft(CourseBuilder b, ChapelRound round)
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
            for (int k = 0; k < RC.DrumCount; k++) Drum(b, round, k);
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
        // them; lattice pictures over the lintel's face towards the porch.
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
            Lattice(b.parent, "RC screen grille", V((west + east) * .5f, (drumTop + tall) * .5f, z + t + .06f), V(east - west, tall - drumTop - .3f, .1f));
        }

        // Door k: its root at its middle on the terrace's height; the rotor (ChapelDrum, a kinematic body) with its floor disc,
        // its grid wall (an unseen solid and a lattice), its shell either side of the openings; the static housing outside the shell east
        // and west; and on the front over its opening what drives it and tells of it (Works).
        static void Drum(CourseBuilder b, ChapelRound round, int k)
        {
            float ground = F(RC.LoftY), r = F(RC.DrumRadius), tall = F(RC.DrumTall), floorTop = F(RC.DrumFloorTop), shell = F(RC.DrumShellThick);
            float open = F(RC.DrumOpenHalf), grid = F(RC.DrumGridThick), house = F(RC.HousingHalf);
            var root = Root(b, Names.Drum(k), V(F(RC.DrumX[k]), ground, F(RC.ScreenZ)));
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
            float mid = (F(RC.HousingIn) + F(RC.HousingOut)) * .5f, thick = F(RC.HousingOut) - F(RC.HousingIn);
            Arc(root, Names.Drum(k) + " housing E", mid, 90f - house, 90f + house, 0f, tall + .2f, thick, Solid.NoClimb);
            Arc(root, Names.Drum(k) + " housing W", mid, 270f - house, 270f + house, 0f, tall + .2f, thick, Solid.NoClimb);
            var toggle = root.gameObject.AddComponent<CameraSeeThroughToggle>();
            toggle.Configure(looks.ToArray());
            Works(b, round, k, out var water, out var wheel, out var pour);
            rotor.gameObject.AddComponent<ChapelDrum>().Configure(round, k, toggle, water, wheel, pour);
        }

        // The water works over door k, on the chapel's front: a bowl of gilded ribs one sees the water in, under it a gilded water wheel,
        // in its hub the lamp - green while the door turns, amber when it is the next. Pictures, over everybody's head.
        const float WheelUp = 1.15f, WheelR = .82f, BowlUp = 2.72f, BowlR = .92f, BowlTall = .88f, WorksOut = 1.02f;

        static void Works(CourseBuilder b, ChapelRound round, int k, out Transform water, out Transform wheel, out GameObject pour)
        {
            string of = " " + k;
            float head = F(RC.LoftY + RC.DoorTall), z = F(RC.FacadeZ);
            var root = Root(b, "RC works" + of, V(F(RC.DrumX[k]), head, z));
            var gold = ChapelLook.Gold;
            var m = new ChapelMason(root, "RC works" + of);
            // The bowl: a paraboloid in ribs and hoops, on a bracket of marble; what stands in it scales about its foot (ChapelDrum).
            Vector3 foot = V(0f, BowlUp, -WorksOut);
            Vector3 On(float turn, float u) => foot + V(Mathf.Sin(turn) * BowlR * Mathf.Sqrt(u), BowlTall * u, Mathf.Cos(turn) * BowlR * Mathf.Sqrt(u));
            for (int i = 0; i < 10; i++)
            {
                var rib = new List<Vector3>();
                for (int j = 0; j <= 8; j++) rib.Add(On(i * Mathf.PI / 5f, j * j / 64f));
                m.Tube(gold, rib, .032f);
            }
            Hoop(m, gold, foot + Vector3.up * BowlTall, BowlR, .07f, 32);
            Hoop(m, gold, foot + Vector3.up * BowlTall * .4f, BowlR * Mathf.Sqrt(.4f), .03f, 28);
            m.Lathe(ChapelLook.Marble, foot + Vector3.down * .16f, Vector3.up, 20, new Vector2(.1f, 0f), new Vector2(.3f, .03f), new Vector2(.3f, .13f), new Vector2(.12f, .19f), new Vector2(0f, .19f));
            foreach (int s in new[] { -1, 1 }) m.Rod(ChapelLook.Marble, foot + V(s * .16f, -.08f, 0f), V(s * .16f, BowlUp - .62f, 0f), .075f, 8);
            // The wheel's axle.
            m.Rod(gold, V(0f, WheelUp, 0f), V(0f, WheelUp, -.32f), .13f, 10);
            m.Raise();
            water = Root(new CourseBuilder(b.kit, root), "Cue bowl water" + of, foot);
            var fill = new ChapelMason(water, "Cue bowl water" + of);
            var profile = new List<Vector2>();
            for (int j = 0; j <= 7; j++) profile.Add(new Vector2((BowlR - .03f) * j / 7f, BowlTall * .97f * j * j / 49f));
            profile.Add(profile[profile.Count - 1]);
            profile.Add(new Vector2(0f, BowlTall * .97f));
            fill.Lathe(ChapelLook.Pool, Vector3.zero, Vector3.up, 28, profile.ToArray());
            fill.Raise();
            // The wheel: two rims, spokes, twelve paddles between them.
            wheel = Root(new CourseBuilder(b.kit, root), "RC water wheel" + of, V(0f, WheelUp, -.34f));
            var w = new ChapelMason(wheel, "RC water wheel" + of);
            const float deep = .56f;
            foreach (float at in new[] { 0f, -deep })
            {
                var rim = new List<Vector3>();
                for (int i = 0; i < 32; i++) rim.Add(V(Mathf.Sin(i * Mathf.PI / 16f) * WheelR * .86f, Mathf.Cos(i * Mathf.PI / 16f) * WheelR * .86f, at));
                w.Tube(gold, rim, .055f, 6, true);
            }
            for (int i = 0; i < 12; i++)
            {
                var turn = Quaternion.Euler(0f, 0f, 30f * i);
                w.Box(i % 2 == 0 ? ChapelLook.Blue : ChapelLook.Marble, turn * V(0f, WheelR * .84f, 0f) + V(0f, 0f, -deep * .5f), V(.06f, .3f, deep - .04f), turn);
                if (i % 2 == 0) w.Rod(gold, V(0f, 0f, -deep), turn * V(0f, WheelR * .84f, 0f) + V(0f, 0f, -deep), .04f, 6);
            }
            w.Lathe(gold, V(0f, 0f, 0f), Vector3.back, 20, new Vector2(.3f, 0f), new Vector2(.3f, deep + .05f), new Vector2(.3f, deep + .05f), new Vector2(.36f, deep + .06f), new Vector2(.36f, deep + .14f), new Vector2(.28f, deep + .14f));
            w.Raise();
            ClockLamp(root, "Cue drum" + of, V(0f, WheelUp, -.34f - deep - .16f), .52f, t => RC.DrumCue(t, round.Seed, k), true);
            var stream = Root(new CourseBuilder(b.kit, root), "Cue bowl pour" + of, Vector3.zero);
            var falls = new ChapelMason(stream, "Cue bowl pour" + of);
            falls.Rod(Foam, foot, V(0f, WheelUp + WheelR * .8f, -WorksOut), .13f, 10);
            falls.Raise();
            pour = stream.gameObject;
            pour.SetActive(false);
        }
    }
}
