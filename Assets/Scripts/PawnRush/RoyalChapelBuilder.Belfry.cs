using System.Collections.Generic;
using UnityEngine;
using RC = ChessFight.Network.RoyalChapelRules;
using Solid = ChessFight.PawnRush.YardKit.Solid;

namespace ChessFight.PawnRush
{
    // ⑤ The belfry (R1131): two bridges up through the crossing tower, each built in its own frame (x across, y up from its
    // floor, z up along it): its floor, its balustrades with a gap either side of the glass, the ledges round the glass's
    // ends, the glass screen (an unseen solid and a leaded lattice, both gone while it is broken) on its posts with their
    // lamps; the bell over it (ChapelBell: its pivot turned to the bridge's heading, the rope a kinematic body with its
    // GrabOnly grip) and the wave's picture; and the landing between the two bridges.
    public static partial class RoyalChapelBuilder
    {
        static void Belfry(CourseBuilder b)
        {
            for (int k = 0; k < RC.BridgeCount; k++) Bridge(b, k);
            float y = F(RC.BridgeY1[0]), x0 = F(RC.LandingX0), x1 = F(RC.LandingX1), z0 = F(RC.BridgeZ1[0]), z1 = F(RC.BridgeZ0[1]), rail = F(RC.RailThick);
            float w = F(RC.BridgeX1[0]) - F(RC.BridgeHalf) - .3f, e = F(RC.BridgeX1[0]) + F(RC.BridgeHalf) + .3f;
            Slab(b, Names.Landing, x0, x1, z0, z1, y);
            Rail(b, "RC landing rail W", x0, x0 + rail, z0, z1, y);
            Rail(b, "RC landing rail E", x1 - rail, x1, z0, z1, y);
            Rail(b, "RC landing rail SW", x0 + rail, w, z0, z0 + rail, y);
            Rail(b, "RC landing rail SE", e, x1 - rail, z0, z0 + rail, y);
            Rail(b, "RC landing rail NW", x0 + rail, w, z1 - rail, z1, y);
            Rail(b, "RC landing rail NE", e, x1 - rail, z1 - rail, z1, y);
            // The tower's bell beams overhead and its piers in the dark beside the landing (pictures).
            foreach (int s in new[] { -1, 1 })
                Picture(b, "RC tower pier", V(s < 0 ? -F(RC.HallHalf) : F(RC.HallHalf) - 2f, F(RC.DeepY), z0 + 1f), V(s < 0 ? -F(RC.HallHalf) + 2f : F(RC.HallHalf), F(RC.ShellTop), z1 - 1f));
        }

        static void Bridge(CourseBuilder b, int k)
        {
            float run = F(RC.BridgeRun(k)), rise = F(RC.BridgeY1[k] - RC.BridgeY0[k]), along = Mathf.Sqrt(run * run + rise * rise), cos = run / along;
            var from = V(F(RC.BridgeX0[k]), F(RC.BridgeY0[k]), F(RC.BridgeZ0[k]));
            var to = V(F(RC.BridgeX1[k]), F(RC.BridgeY1[k]), F(RC.BridgeZ1[k]));
            var root = b.Group(Names.Bridge(k));
            root.localPosition = from;
            root.localRotation = Quaternion.LookRotation(to - from, Vector3.up);
            var bb = new CourseBuilder(b.kit, root);
            float half = F(RC.BridgeHalf), rail = F(RC.RailThick), ledge = F(RC.LedgeWide), lh = F(RC.LedgeHalfLong), gap = F(RC.LedgeGap);
            float zg = F(RC.GlassAlong) / cos, tall = F(RC.GlassTall), thick = F(RC.GlassThick);
            var bell = Bell(b, k);
            FloorNC(bb, Names.Bridge(k) + " floor", -half, half, -SlabDeep, 0f, -1f, along + 1f, true);
            foreach (int s in new[] { -1, 1 })
            {
                string n = s < 0 ? "W" : "E";
                float x0 = s < 0 ? -half - rail : half, x1 = s < 0 ? -half : half + rail;
                Rail(bb, Names.Bridge(k) + " rail " + n, x0, x1, .3f, zg - lh, 0f);
                Rail(bb, Names.Bridge(k) + " rail " + n + " glass", x0, x1, zg - lh + gap, zg + lh - gap, 0f);
                Rail(bb, Names.Bridge(k) + " rail " + n + " on", x0, x1, zg + lh, along - .3f, 0f);
                // The ledge round the glass's end: flush with the floor, outside the rail, nothing on its far side.
                FloorNC(bb, Names.Bridge(k) + " ledge " + n, s < 0 ? -half - rail - ledge : half, s < 0 ? -half : half + rail + ledge, -SlabDeep, 0f, zg - lh, zg + lh, true);
                Block(bb, Names.Glass(k) + " post " + n, x0, x1, 0f, tall + .3f, zg - .3f, zg + .3f);
                Lamp(root, "Cue glass " + k + " " + n, V(s * (half + rail * .5f), tall + .6f, zg), .4f, () => bell.GlassCue);
            }
            var glass = Unseen(Block(bb, Names.Glass(k), -half, half, 0f, tall, zg - thick * .5f, zg + thick * .5f));
            var panes = Lattice(root, Names.Glass(k) + " pane", V(0f, tall * .5f, zg), V(half * 2f, tall, .1f));
            Picture(bb, Names.Glass(k) + " header", V(-half - rail, tall, zg - .2f), V(half + rail, tall + .35f, zg + .2f));
            bell.Configure(k, bell.Rope, new[] { glass.GetComponent<Collider>() }, panes.ToArray(), bell.WavePicture);
        }

        // Bridge k's bell: its pivot BellPivotOver over the bridge at RopeAlong, turned to the bridge's heading; the bell,
        // its beam, the rope (a picture) and its grip (GrabOnly) on a kinematic body; its lamp; the wave's picture.
        static ChapelBell Bell(CourseBuilder b, int k)
        {
            RC.BridgePoint(k, RC.RopeAlong, 0, out double x, out double y, out double z);
            float yaw = F(RC.BridgeYaw(k)), pivotOver = F(RC.BellPivotOver), len = F(RC.RopeLong), grip = F(RC.RopeGrip);
            var root = Root(b, Names.Bell(k), V(F(x), F(y) + pivotOver, F(z)), yaw);
            var bell = root.gameObject.AddComponent<ChapelBell>();
            // Its beam, wall to wall across the tower at the pivot (a picture in the section frame, not turned with the bridge).
            float beamY = F(y) + pivotOver + .45f, half = F(RC.HallHalf);
            Picture(b, Names.Bell(k) + " beam", V(-half, beamY, F(z) - .25f), V(half, beamY + .5f, F(z) + .25f));
            YardKit.Cone(root, Names.Bell(k) + " bell", V(0f, -1.2f, 0f), 2.2f, 1.9f, Grey);
            YardKit.Ball(root, Names.Bell(k) + " crown", V(0f, .45f, 0f), .6f, Grey, Solid.None);
            var rope = Body(root, Names.Bell(k) + " rope");
            YardKit.Cylinder(rope.transform, Names.Bell(k) + " rope cord", V(0f, -(len - grip) * .5f - .4f, 0f), Vector3.up, .1f, len - grip - .8f, Grey, Solid.None);
            YardKit.Cylinder(rope.transform, Names.Bell(k) + " grip", V(0f, -len + grip * .5f, 0f), Vector3.up, 2f * F(RC.RopeGripRadius), grip, Grey, Solid.GrabOnly);
            var wave = YardKit.Box(b.parent, "Cue wave " + k, V(F(x), F(y), F(z)),
                                   V(2f * F(RC.BridgeHalf + RC.RailThick + RC.LedgeWide), F(RC.WaveTall), .35f), RoyalVaultLook.CueRed, Solid.None, Quaternion.Euler(0f, yaw, 0f));
            wave.SetActive(false);
            bell.Configure(k, rope, new Collider[0], new Renderer[0], wave.transform);
            Lamp(root, "Cue bell " + k, V(0f, -2.4f, 0f), .45f, () => bell.Cue);
            return bell;
        }
    }
}
