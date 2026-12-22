using UnityEngine;
using RC = ChessFight.Network.RoyalChapelRules;
using Solid = ChessFight.PawnRush.YardKit.Solid;

namespace ChessFight.PawnRush
{
    // ⑦ The altar (R1131; v3 12-23: on the belfry's far side, its middle at AltarX): the altar's foot where the bell bridge
    // ends (CP6), the altar steps up to the exit platform between balustrades, the crown arch over the platform, the gate in
    // the north wall (Shell); either side of the steps a tall altar candlestick on its plinth (in place of the spec's bishop
    // statues: no chess piece's shape - the upper palace shows no pieces standing about). Built about its own middle line.
    public static partial class RoyalChapelBuilder
    {
        static void Altar(CourseBuilder section)
        {
            var b = new CourseBuilder(section.kit, Root(section, "RC altar", V(F(RC.AltarX), 0f, 0f)));
            float foot = F(RC.AltarY), z0 = F(RC.AltarZ0), s0 = F(RC.StairsZ0), s1 = F(RC.StairsZ1), top = F(RC.ExitY), z1 = F(RC.ExitZ);
            float half = F(RC.AltarHalf), plat = F(RC.PlatformHalf), rail = F(RC.RailThick), deep = F(RC.DeepY);
            Slab(b, Names.AltarFoot, -half, half, z0, s0, foot);
            Rail(b, "RC altar foot rail W", -half, -half + rail, z0, s0, foot);
            Rail(b, "RC altar foot rail E", half - rail, half, z0, s0, foot);
            // Its south edge either side of the bridge's head (which comes in aslant).
            RC.BridgeFrame.To(-RC.BridgeHalf, RC.BridgeRun, out double wx, out double wz);
            RC.BridgeFrame.To(RC.BridgeHalf, RC.BridgeRun, out double ex, out double ez);
            float w = F(wx - RC.AltarX - (RC.AltarZ0 - wz) * System.Math.Tan(-RC.BridgeYaw / RC.Rad)), e = F(ex - RC.AltarX + (ez - RC.AltarZ0) * System.Math.Tan(-RC.BridgeYaw / RC.Rad));
            Rail(b, "RC altar foot rail SW", -half + rail, w - .1f, z0, z0 + rail, foot);
            Rail(b, "RC altar foot rail SE", e + .1f, half - rail, z0, z0 + rail, foot);
            var steps = b.Ramp(Names.Steps, -half, half, s0, s1, foot, top, 3f);
            Walkable(steps, true);
            // The treads (pictures on the ramp).
            int treads = 12;
            for (int i = 0; i < treads; i++)
            {
                float za = s0 + (s1 - s0) * i / treads, zb = s0 + (s1 - s0) * (i + 1) / treads, y = foot + (top - foot) * (i + 1) / treads;
                Picture(b, "RC altar tread", V(-half + rail, y - .25f, za), V(half - rail, y, zb));
            }
            foreach (int s in new[] { -1, 1 })
            {
                string n = s < 0 ? "W" : "E";
                b.SlopeBetween("RC altar steps rail " + n, V(s * (half - rail * .5f), foot, s0), V(s * (half - rail * .5f), top, s1), rail, 3f, F(RC.RailTall), b.kit.wallNoClimb, true);
                // A tall altar candlestick on its plinth beside the steps (pictures on a solid plinth). The spec's bishop
                // statues are left out: a robed figure in grey (a cone and a ball) reads as a chess pawn, and the upper
                // palace shows no pieces standing about.
                float x = s * (half + 1f), z = (s0 + s1) * .5f, stand = top - 1f;
                Block(b, "RC candlestick plinth " + n, x - .7f, x + .7f, deep, stand, z - .7f, z + .7f);
                YardKit.Cylinder(b.parent, "RC candlestick foot " + n, V(x, stand + .15f, z), Vector3.up, 1.3f, .3f, Grey, Solid.None);
                YardKit.Cylinder(b.parent, "RC candlestick shaft " + n, V(x, stand + 1.9f, z), Vector3.up, .28f, 3.2f, Grey, Solid.None);
                for (int i = 0; i < 3; i++)
                    YardKit.Cylinder(b.parent, "RC candlestick knop " + n, V(x, stand + .9f + i * 1f, z), Vector3.up, .5f, .14f, Grey, Solid.None);
                YardKit.Cylinder(b.parent, "RC candlestick pan " + n, V(x, stand + 3.55f, z), Vector3.up, .95f, .1f, Grey, Solid.None);
                YardKit.Cylinder(b.parent, "RC candlestick candle " + n, V(x, stand + 4.35f, z), Vector3.up, .38f, 1.5f, Grey, Solid.None);
            }
            Slab(b, Names.Platform, -plat, plat, s1, z1, top);
            Block(b, "RC exit platform mass", -plat, plat, deep, top - SlabDeep, s1, z1);
            Rail(b, "RC exit platform rail W", -plat, -plat + rail, s1, z1, top);
            Rail(b, "RC exit platform rail E", plat - rail, plat, s1, z1, top);
            // The crown arch: two posts and a lintel, a crown over it (pictures but the posts).
            float az = F(RC.ArchZ), ah = F(RC.ArchHalf), at = F(RC.ArchTall);
            Block(b, "RC crown arch W", -ah - .6f, -ah, top, top + at, az - .3f, az + .3f);
            Block(b, "RC crown arch E", ah, ah + .6f, top, top + at, az - .3f, az + .3f);
            Picture(b, "RC crown arch lintel", V(-ah - .6f, top + at, az - .3f), V(ah + .6f, top + at + .7f, az + .3f));
            YardKit.Ring(b.parent, "RC crown", V(0f, top + at + 1.4f, az), Vector3.up, .9f, .2f, .5f, 16, Grey, Solid.None);
            for (int i = 0; i < 5; i++)
            {
                float a = (i - 2) * 18f * Mathf.Deg2Rad;
                YardKit.Ball(b.parent, "RC crown point", V(Mathf.Sin(a) * .9f, top + at + 1.85f, az), .22f, Grey, Solid.None);
            }
        }
    }
}
