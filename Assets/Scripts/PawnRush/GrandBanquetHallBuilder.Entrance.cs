using ChessFight.Gameplay;
using UnityEngine;
using Look = ChessFight.PawnRush.RoyalClockTowerLook;

namespace ChessFight.PawnRush
{
    // The way into the hall (R1176). The user 12-24: "대연회장의 입구의 시야가 꽉 막혀있어. 입장할 때부터 오 여긴 어떤 맵이구나가
    // 느껴져야 하는데, 처음 보는 광경이 벽이야. 심지어 오른쪽으로 이동해야해." The doorway was in the middle of the south wall
    // behind the servery's screens (6 m of walnut, 6 m in front of whoever came in), and the way went 15 m east along them.
    // Now the doorway stands over the servery, straight in front of the long table, EntryY up: whoever comes in stands on a
    // landing over the whole ball - the queens, the table, the king's balcony where the way ends - and goes straight down a
    // grand stair to the servery's step-off, as high as the counter and the trays. The screens are gone; what they kept
    // apart the stair's height and its rails do:
    //
    //   landing    x 11..23, z 0..2, EntryY; a cabinet of china shuts its east end off from the kitchen
    //   stair      x 13.2..22, z 2..9, down to TrayY (18.9 degrees)
    //   step-off   x 13.2..22, z 9..12, TrayY: joined to the counter; the magician throws onto it (LandingZ)
    //   way back   a ramp from the servery's floor up to the step-off's north side: whoever falls off a tray or the counter
    //              walks up again
    //   west side  a drop to the dance floor's kill volume behind rails, and a thin kill volume over it, so nobody leaps from
    //              the stair onto a passing queen's gown
    public static partial class GrandBanquetHallBuilder
    {
        public const float DoorX = 17f, DoorHalf = 6f, EntryY = 4.8f, DoorH = 7f;
        public const float LandingEnd = 2f, StairEnd = 9f, StepOffX0 = 13.2f, StepOffZ1 = CounterZ1, WayBackX = 16.2f, WayBackZ1 = 13.8f;
        const float EntryRail = 1.1f, EntryRailW = .2f;
        const int StairSteps = 16;

        static void Entrance(CourseBuilder b)
        {
            // the landing, the stair, the step-off
            Marbled(b, "BH landing", DoorX - DoorHalf, DoorX + DoorHalf, 0f, LandingEnd, EntryY);
            var ramp = b.Ramp("BH stair", StepOffX0, CounterX0, LandingEnd, StairEnd, EntryY, TrayY, EntryY);
            ramp.GetComponent<MeshRenderer>().enabled = false;
            Shape(b, "BH stair look", V((StepOffX0 + CounterX0) * .5f, 0f, LandingEnd), 0f,
                  BanquetHallShapes.Stair(CounterX0 - StepOffX0, StairEnd - LandingEnd, EntryY - TrayY, TrayY, StairSteps));
            Marbled(b, "BH step-off", StepOffX0, CounterX0, StairEnd, StepOffZ1, TrayY);
            // the way back up from the servery's floor
            Marbled(b, "BH way back head", StepOffX0, WayBackX, StepOffZ1, WayBackZ1, TrayY);
            const float run = 7.4f;
            b.RampX("BH way back", StepOffZ1, WayBackZ1, WayBackX, WayBackX + run, TrayY, 0f, .4f).GetComponent<MeshRenderer>().enabled = false;
            Shape(b, "BH way back look", V(WayBackX, 0f, (StepOffZ1 + WayBackZ1) * .5f + .03f), 90f,
                  BanquetHallShapes.Slope(WayBackZ1 - StepOffZ1 - .06f, run, TrayY));

            // the cabinet of china between the landing and the kitchen, and the block that joins the counter to it
            const float x0 = DoorX + DoorHalf, x1 = 25.6f, cabinetZ = CounterZ0 - .1f, cabinetTop = EntryY + 2.6f;
            Marbled(b, "BH counter end", CounterX0, x0, LandingEnd, CounterZ0, TrayY);
            Wall(b, "BH servery cabinet", x0, x1, 0f, cabinetTop, 0f, cabinetZ).GetComponent<MeshRenderer>().enabled = false;
            Panelled(b, "BH servery cabinet look", V((x0 + x1) * .5f, TrayY, cabinetZ * .5f), 0f, x1 - x0, cabinetTop - TrayY, cabinetZ, true);

            // the rails
            float west = DoorX - DoorHalf, w = EntryRailW;
            RailZ(b, "BH landing rail W", west, 0f, LandingEnd, EntryY);
            RailX(b, "BH landing rail NW", west + w, StepOffX0 + w, LandingEnd - w, EntryY);
            RailX(b, "BH landing rail NE", CounterX0 - w, x0, LandingEnd - w, EntryY);
            RailStair(b, "BH stair rail W", StepOffX0);
            RailStair(b, "BH stair rail E", CounterX0 - w);
            RailZ(b, "BH step-off rail W", StepOffX0, StairEnd, WayBackZ1, TrayY);
            RailX(b, "BH step-off rail N", StepOffX0 + w, WayBackX, WayBackZ1 - w, TrayY);
            RailZ(b, "BH servery rail W", StepOffX0, WayBackZ1, TableZ0, 0f);
        }

        // A block from the hall's floor to `top`, walked on: a plain unseen collider under a marble picture.
        static void Marbled(CourseBuilder b, string name, float x0, float x1, float z0, float z1, float top)
        {
            var go = Wall(b, name, x0, x1, 0f, top, z0, z1);
            go.AddComponent<CourseFloor>();
            go.GetComponent<MeshRenderer>().enabled = false;
            Shape(b, name + " look", V((x0 + x1) * .5f, 0f, (z0 + z1) * .5f), 0f, BanquetHallShapes.Block(V(x1 - x0, top, z1 - z0)));
        }

        static void RailX(CourseBuilder b, string name, float x0, float x1, float z, float floor)
        {
            Wall(b, name, x0, x1, floor, floor + EntryRail, z, z + EntryRailW).GetComponent<MeshRenderer>().enabled = false;
            Railed(b, name + " look", V((x0 + x1) * .5f, floor, z + EntryRailW * .5f), false, x1 - x0, EntryRail);
        }

        static void RailZ(CourseBuilder b, string name, float x, float z0, float z1, float floor)
        {
            Wall(b, name, x, x + EntryRailW, floor, floor + EntryRail, z0, z1).GetComponent<MeshRenderer>().enabled = false;
            Railed(b, name + " look", V(x + EntryRailW * .5f, floor, (z0 + z1) * .5f), true, z1 - z0, EntryRail);
        }

        static void RailStair(CourseBuilder b, string name, float x)
        {
            b.Slope(name, x, x + EntryRailW, LandingEnd, StairEnd, EntryY, TrayY, .1f, EntryRail, Look.NoClimb, true)
             .GetComponent<MeshRenderer>().enabled = false;
            // along its own +x, turned to run north (+z)
            Shape(b, name + " look", V(x + EntryRailW * .5f, (EntryY + TrayY) * .5f, (LandingEnd + StairEnd) * .5f), -90f,
                  BanquetHallShapes.RailDown(StairEnd - LandingEnd, EntryRail, EntryY - TrayY));
        }

        // A picture made in code (gilt, walnut, marble; GrandBanquetHallDressing.Props gives it the library's materials).
        static GameObject Shape(CourseBuilder b, string name, Vector3 at, float yaw, Mesh mesh)
        {
            var look = new GameObject(name);
            look.transform.SetParent(b.parent, false);
            look.transform.localPosition = at;
            look.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
            look.AddComponent<MeshFilter>().sharedMesh = mesh;
            look.AddComponent<MeshRenderer>().sharedMaterials = new[] { Brass, Walnut, Cloth, Crystal };
            return look;
        }
    }
}
