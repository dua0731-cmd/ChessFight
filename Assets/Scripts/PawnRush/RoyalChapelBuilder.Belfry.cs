using System.Collections.Generic;
using UnityEngine;
using RC = ChessFight.Network.RoyalChapelRules;
using Solid = ChessFight.PawnRush.YardKit.Solid;

namespace ChessFight.PawnRush
{
    // ⑥ ⑦ The belfry (R1131; v2 12-22: bridge 1 across the hall from tribune to tribune with two true ropes, bridge 2's
    // three ropes, no landing between): two bridges, each built in its own frame (x across, y up from its floor, z up along it): its floor,
    // its balustrades with a gap either side of the glass, the ledges round the glass's ends, the glass screen (an unseen
    // solid and a leaded lattice, both gone while it is broken) on its posts with their lamps; its bells (ChapelBell: each
    // one's pivot turned to the bridge's heading, the rope a kinematic body with its GrabOnly grip) on their beam, and
    // each bell's wave picture.
    public static partial class RoyalChapelBuilder
    {
        static void Belfry(CourseBuilder b)
        {
            for (int k = 0; k < RC.BridgeCount; k++) Bridge(b, k);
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
            var bells = new List<ChapelBell>();
            for (int i = 0; i < RC.BellCount; i++)
                if (RC.BellBridge[i] == k) bells.Add(Bell(b, i));
            BellBeam(b, k);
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
                Lamp(root, "Cue glass " + k + " " + n, V(s * (half + rail * .5f), tall + .6f, zg), .4f, () => GlassCueOf(bells));
            }
            var glass = Unseen(Block(bb, Names.Glass(k), -half, half, 0f, tall, zg - thick * .5f, zg + thick * .5f));
            var panes = Lattice(root, Names.Glass(k) + " pane", V(0f, tall * .5f, zg), V(half * 2f, tall, .1f));
            Picture(bb, Names.Glass(k) + " header", V(-half - rail, tall, zg - .2f), V(half + rail, tall + .35f, zg + .2f));
            // Every bell of the bridge holds its glass and knows the others over it; only a true one (both of bridge 1's, the
            // round's seed's on bridge 2) ever breaks it.
            foreach (var bell in bells)
                bell.Configure(bell.BellIndex, bell.Rope, new[] { glass.GetComponent<Collider>() }, panes.ToArray(), bell.WavePicture,
                               bells.FindAll(o => o != bell).ToArray());
        }

        // The glass's lamps: open (green) while any true bell's ring has it broken, blinking in the last of it, else red.
        static RC.Cue GlassCueOf(List<ChapelBell> bells)
        {
            var cue = RC.Cue.Stop;
            foreach (var bell in bells)
            {
                if (!bell.IsTrue) continue;
                var c = bell.GlassCue;
                if (c == RC.Cue.Go) return c;
                if (c == RC.Cue.Warn) cue = c;
            }
            return cue;
        }

        // Bridge k's bell beam: across the bridge at its ropes, over their pivots, from wall pier to wall pier (a picture).
        static void BellBeam(CourseBuilder b, int k)
        {
            RC.BridgePoint(k, RC.RopeAlong, 0, out double x, out double y, out double z);
            var beam = Root(b, Names.Bridge(k) + " bell beam", V(F(x), F(y + RC.BellPivotOver) + .7f, F(z)), F(RC.BridgeYaw(k)));
            Part(beam, Names.Bridge(k) + " bell beam", Vector3.zero, V(2f * F(RC.BridgeHalf) + 4f, .5f, .5f), Solid.None);
            foreach (int s in new[] { -1, 1 })
                Part(beam, Names.Bridge(k) + " bell beam post", V(s * (F(RC.BridgeHalf) + 1.8f), -F(RC.BellPivotOver) * .5f + .2f, 0f), V(.4f, F(RC.BellPivotOver), .4f), Solid.None);
        }

        // Bell i: its pivot BellPivotOver over its bridge at RopeAlong, BellD to the right of the middle line, turned to the
        // bridge's heading; the bell, the rope (a picture) and its grip (GrabOnly) on a kinematic body; its lamp; the wave's
        // picture (shown only by the true bell).
        static ChapelBell Bell(CourseBuilder b, int i)
        {
            int k = RC.BellBridge[i];
            RC.BridgePoint(k, RC.RopeAlong, RC.BellD[i], out double x, out double y, out double z);
            float yaw = F(RC.BridgeYaw(k)), pivotOver = F(RC.BellPivotOver), len = F(RC.RopeLong), grip = F(RC.RopeGrip);
            float size = RC.RopeCount(k) > 1 ? 1.7f : 2.2f;
            var root = Root(b, Names.Bell(i), V(F(x), F(y) + pivotOver, F(z)), yaw);
            var bell = root.gameObject.AddComponent<ChapelBell>();
            YardKit.Cone(root, Names.Bell(i) + " bell", V(0f, -1.2f * size / 2.2f, 0f), size, 1.9f * size / 2.2f, Grey);
            YardKit.Ball(root, Names.Bell(i) + " crown", V(0f, .45f, 0f), .6f, Grey, Solid.None);
            var rope = Body(root, Names.Bell(i) + " rope");
            YardKit.Cylinder(rope.transform, Names.Bell(i) + " rope cord", V(0f, -(len - grip) * .5f - .4f, 0f), Vector3.up, .1f, len - grip - .8f, Grey, Solid.None);
            YardKit.Cylinder(rope.transform, Names.Bell(i) + " grip", V(0f, -len + grip * .5f, 0f), Vector3.up, 2f * F(RC.RopeGripRadius), grip, Grey, Solid.GrabOnly);
            RC.BridgePoint(k, RC.RopeAlong, 0, out double wx, out double wy, out double wz);
            var wave = YardKit.Box(b.parent, "Cue wave " + i, V(F(wx), F(wy), F(wz)),
                                   V(2f * F(RC.BridgeHalf + RC.RailThick + RC.LedgeWide), F(RC.WaveTall), .35f), RoyalVaultLook.CueRed, Solid.None, Quaternion.Euler(0f, yaw, 0f));
            wave.SetActive(false);
            bell.Configure(i, rope, new Collider[0], new Renderer[0], wave.transform);
            Lamp(root, "Cue bell " + i, V(0f, -2.4f, 0f), .45f, () => bell.Cue);
            return bell;
        }
    }
}
