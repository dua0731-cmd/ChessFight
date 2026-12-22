using System.Collections.Generic;
using UnityEngine;
using RC = ChessFight.Network.RoyalChapelRules;
using Solid = ChessFight.PawnRush.YardKit.Solid;

namespace ChessFight.PawnRush
{
    // ⑥ The bell bridge (R1131; v3 12-23: one bridge from the east gallery through the nave's north wall up to the altar's
    // foot, two gates on it), built in its own frame (x across, y up from its floor, z up along it): its floor, its
    // balustrades, the two glass screens (each an unseen solid and a leaded lattice, both gone for good once its true bell
    // has broken it) on their posts with their lamps; the bells (ChapelBell: each one's pivot turned to the bridge's heading,
    // the rope a kinematic body with its GrabOnly grip) on their beams, three before each glass, and each gate's wave picture.
    public static partial class RoyalChapelBuilder
    {
        static void Belfry(CourseBuilder b)
        {
            float run = F(RC.BridgeRun), rise = F(RC.AltarY - RC.GalleryY), along = Mathf.Sqrt(run * run + rise * rise), cos = run / along;
            var from = V(F(RC.BridgeX0), F(RC.GalleryY), F(RC.BridgeZ0));
            var to = V(F(RC.BridgeX1), F(RC.AltarY), F(RC.BridgeZ1));
            var root = b.Group(Names.Bridge);
            root.localPosition = from;
            root.localRotation = Quaternion.LookRotation(to - from, Vector3.up);
            var bb = new CourseBuilder(b.kit, root);
            float half = F(RC.BridgeHalf), rail = F(RC.RailThick), tall = F(RC.GlassTall), thick = F(RC.GlassThick);
            FloorNC(bb, Names.Bridge + " floor", -half, half, -SlabDeep, 0f, -.6f, along + .4f, true);
            // Level at its head, on to the altar's foot, a finger's breadth under it.
            var head = new CourseBuilder(b.kit, Root(b, Names.Bridge + " head", to, F(RC.BridgeYaw)));
            FloorNC(head, Names.Bridge + " head", -half, half, -SlabDeep, -.01f, 0f, 2.6f);
            Rail(head, Names.Bridge + " head rail W", -half - rail, -half, -.2f, 1.45f, 0f);
            foreach (int s in new[] { -1, 1 })
            {
                string n = s < 0 ? "W" : "E";
                float x0 = s < 0 ? -half - rail : half, x1 = s < 0 ? -half : half + rail, at = .2f;
                for (int g = 0; g < RC.GateCount; g++)
                {
                    float zg = F(RC.GateGlass[g]) / cos;
                    Rail(bb, Names.Bridge + " rail " + n + g, x0, x1, at, zg - .3f, 0f);
                    Block(bb, Names.Glass(g) + " post " + n, x0, x1, -SlabDeep, tall + .3f, zg - .3f, zg + .3f);
                    at = zg + .3f;
                }
                Rail(bb, Names.Bridge + " rail " + n + " on", x0, x1, at, along - .2f, 0f);
            }
            for (int g = 0; g < RC.GateCount; g++)
            {
                var bells = new List<ChapelBell>();
                for (int i = 0; i < RC.BellCount; i++)
                    if (RC.BellGate(i) == g) bells.Add(Bell(b, i));
                BellBeam(b, g);
                float zg = F(RC.GateGlass[g]) / cos;
                var glass = Unseen(Block(bb, Names.Glass(g), -half, half, 0f, tall, zg - thick * .5f, zg + thick * .5f));
                var panes = Lattice(root, Names.Glass(g) + " pane", V(0f, tall * .5f, zg), V(half * 2f, tall, .1f));
                Picture(bb, Names.Glass(g) + " header", V(-half - rail, tall, zg - .2f), V(half + rail, tall + .35f, zg + .2f));
                foreach (int s in new[] { -1, 1 })
                    Lamp(root, "Cue glass " + g + " " + (s < 0 ? "W" : "E"), V(s * (half + rail * .5f), tall + .6f, zg), .4f, () => RC.GlassCue(bells.Exists(o => o.GlassOpen)));
                // Every bell of the gate holds its glass; only the true one, the round's seed's, ever breaks it.
                foreach (var bell in bells) bell.Configure(bell.BellIndex, bell.Rope, new[] { glass.GetComponent<Collider>() }, panes.ToArray(), bell.WavePicture);
            }
        }

        // Gate g's bell beam: across the bridge at its ropes, over their pivots, on two posts (a picture).
        static void BellBeam(CourseBuilder b, int g)
        {
            RC.BridgePoint(RC.GateRope[g], 0, out double x, out double y, out double z);
            var beam = Root(b, Names.Bridge + " beam " + g, V(F(x), F(y + RC.BellPivotOver) + .7f, F(z)), F(RC.BridgeYaw));
            Part(beam, Names.Bridge + " bell beam", Vector3.zero, V(2f * F(RC.BridgeHalf) + 3f, .5f, .5f), Solid.None);
            foreach (int s in new[] { -1, 1 })
                Part(beam, Names.Bridge + " bell beam post", V(s * (F(RC.BridgeHalf) + 1f), -F(RC.BellPivotOver) * .5f - .1f, 0f), V(.4f, F(RC.BellPivotOver) + 1f, .4f), Solid.None);
        }

        // Bell i: its pivot BellPivotOver over the bridge at its gate's ropes, RopeD to the right of the middle line, turned to
        // the bridge's heading; the bell, the rope (a picture) and its grip (GrabOnly) on a kinematic body; its lamp; the
        // wave's picture (shown only by the true bell).
        static ChapelBell Bell(CourseBuilder b, int i)
        {
            int gate = RC.BellGate(i);
            RC.BridgePoint(RC.GateRope[gate], RC.RopeD[RC.BellRope(i)], out double x, out double y, out double z);
            float yaw = F(RC.BridgeYaw), pivotOver = F(RC.BellPivotOver), len = F(RC.RopeLong), grip = F(RC.RopeGrip);
            const float size = 1.7f;
            var root = Root(b, Names.Bell(i), V(F(x), F(y) + pivotOver, F(z)), yaw);
            var bell = root.gameObject.AddComponent<ChapelBell>();
            YardKit.Cone(root, Names.Bell(i) + " bell", V(0f, -1.2f * size / 2.2f, 0f), size, 1.9f * size / 2.2f, Grey);
            YardKit.Ball(root, Names.Bell(i) + " crown", V(0f, .45f, 0f), .6f, Grey, Solid.None);
            var rope = Body(root, Names.Bell(i) + " rope");
            YardKit.Cylinder(rope.transform, Names.Bell(i) + " rope cord", V(0f, -(len - grip) * .5f - .4f, 0f), Vector3.up, .1f, len - grip - .8f, Grey, Solid.None);
            YardKit.Cylinder(rope.transform, Names.Bell(i) + " grip", V(0f, -len + grip * .5f, 0f), Vector3.up, 2f * F(RC.RopeGripRadius), grip, Grey, Solid.GrabOnly);
            RC.BridgePoint(RC.GateRope[gate], 0, out double wx, out double wy, out double wz);
            var wave = YardKit.Box(b.parent, "Cue wave " + i, V(F(wx), F(wy), F(wz)),
                                   V(2f * F(RC.BridgeHalf), F(RC.WaveTall), .35f), RoyalVaultLook.CueRed, Solid.None, Quaternion.Euler(0f, yaw, 0f));
            wave.SetActive(false);
            bell.Configure(i, rope, new Collider[0], new Renderer[0], wave.transform);
            Lamp(root, "Cue bell " + i, V(0f, -2.4f, 0f), .45f, () => bell.Cue);
            return bell;
        }
    }
}
