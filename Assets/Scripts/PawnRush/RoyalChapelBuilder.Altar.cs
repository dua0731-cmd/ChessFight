using UnityEngine;
using RC = ChessFight.Network.RoyalChapelRules;
using Solid = ChessFight.PawnRush.YardKit.Solid;

namespace ChessFight.PawnRush
{
    // ⑥ The altar (R1131): the second bridge's landing at the altar's foot (CP5), the altar steps up to the exit platform
    // between balustrades, the crown arch over the platform, the gate in the north wall (Shell) with the rose window over
    // it; either side of the steps a tall altar candlestick on its plinth (in place of the spec's bishop statues: no chess
    // piece's shape - the upper palace shows no pieces standing about).
    public static partial class RoyalChapelBuilder
    {
        static void Altar(CourseBuilder b)
        {
            float foot = F(RC.BridgeY1[1]), z0 = F(RC.BridgeZ1[1]), s0 = F(RC.StairsZ0), s1 = F(RC.StairsZ1), top = F(RC.ExitY), z1 = F(RC.ExitZ);
            float half = F(RC.AltarHalf), plat = F(RC.PlatformHalf), rail = F(RC.RailThick), bridge = F(RC.BridgeHalf), deep = F(RC.DeepY);
            Slab(b, Names.AltarFoot, -half, half, z0, s0, foot);
            Rail(b, "RC altar foot rail W", -half, -half + rail, z0, s0, foot);
            Rail(b, "RC altar foot rail E", half - rail, half, z0, s0, foot);
            Rail(b, "RC altar foot rail SW", -half + rail, -bridge - .3f, z0, z0 + rail, foot);
            Rail(b, "RC altar foot rail SE", bridge + .3f, half - rail, z0, z0 + rail, foot);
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
                float x = s * (half + 2.2f), z = (s0 + s1) * .5f, stand = top - 1f;
                Block(b, "RC candlestick plinth " + n, x - .9f, x + .9f, deep, stand, z - .9f, z + .9f);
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
            // The rose window over the gate.
            YardKit.Ring(b.parent, "RC rose window", V(0f, top + F(RC.GateTall) + 6f, z1 - .05f), Vector3.forward, 4.2f, .35f, .2f, 32, Grey, Solid.None);
            for (int i = 0; i < 8; i++)
            {
                float a = i * 22.5f;
                Part(b.parent, "RC rose window tracery", V(0f, top + F(RC.GateTall) + 6f, z1 - .1f), V(8.2f, .15f, .1f), Solid.None, Quaternion.Euler(0f, 0f, a));
            }
        }
    }
}
