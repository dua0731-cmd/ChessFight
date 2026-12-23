using UnityEngine;
using RC = ChessFight.Network.RoyalChapelRules;
using Solid = ChessFight.PawnRush.YardKit.Solid;

namespace ChessFight.PawnRush
{
    // ⑦ The altar (R1131; v3 12-23: on the crossing's far side, its middle at AltarX): the altar's foot with an apron out to
    // where the censers come in, square to their way (CP7), the altar steps up to the exit platform between balustrades, the crown arch over the platform, the gate in
    // the north wall (Shell); either side of the steps a tall altar candlestick on its plinth (in place of the spec's bishop
    // statues: no chess piece's shape - the upper palace shows no pieces standing about). Built about its own middle line.
    public static partial class RoyalChapelBuilder
    {
        const int AltarTreads = 12;

        static void Altar(CourseBuilder section)
        {
            var b = new CourseBuilder(section.kit, Root(section, "RC altar", V(F(RC.AltarX), 0f, 0f)));
            float foot = F(RC.AltarY), z0 = F(RC.AltarZ0), s0 = F(RC.StairsZ0), s1 = F(RC.StairsZ1), top = F(RC.ExitY), z1 = F(RC.ExitZ);
            float half = F(RC.AltarHalf), plat = F(RC.PlatformHalf), rail = F(RC.RailThick), deep = F(RC.DeepY);
            Slab(b, Names.AltarFoot, -half, half, z0, s0, foot);
            Block(b, "RC altar foot mass", -half, half, deep, foot - SlabDeep, z0, s1);
            Rail(b, "RC altar foot rail W", -half, -half + rail, z0, s0, foot);
            Rail(b, "RC altar foot rail E", half - rail, half, z0, s0, foot);
            // The apron: from the foot's south edge out to the line the censers come up to.
            RC.BridgeFrame.To(-RC.BridgeHalf, RC.BridgeRun, out double wx, out double wz);
            RC.BridgeFrame.To(RC.BridgeHalf, RC.BridgeRun, out double ex, out double ez);
            float w = F(wx - RC.AltarX), e = F(ex - RC.AltarX);
            Prism(b, Names.AltarFoot + " apron", new[] { new Vector2(w, F(wz)), new Vector2(e, F(ez)), new Vector2(e, z0 + .1f), new Vector2(w, z0 + .1f) }, deep, true, foot - .004f);
            RailLine(b, "RC altar foot rail apron W", new Vector2(w, F(wz)), new Vector2(w, z0), foot, 1);
            Rail(b, "RC altar foot rail SW", -half + rail, w, z0, z0 + rail, foot);
            Rail(b, "RC altar foot rail SE", e, half - rail, z0, z0 + rail, foot);
            var steps = b.Ramp(Names.Steps, -half, half, s0, s1, foot, top, 3f);
            Walkable(steps, true);
            // The treads (pictures on the ramp).
            const int treads = AltarTreads;
            for (int i = 0; i < treads; i++)
            {
                float za = s0 + (s1 - s0) * i / treads, zb = s0 + (s1 - s0) * (i + 1) / treads, y = foot + (top - foot) * (i + 1) / treads;
                Picture(b, "RC altar tread", V(-half + rail, y - .25f, za), V(half - rail, y, zb));
            }
            foreach (int s in new[] { -1, 1 })
            {
                string n = s < 0 ? "W" : "E";
                b.SlopeBetween("RC altar steps rail " + n, V(s * (half - rail * .5f), foot, s0), V(s * (half - rail * .5f), top, s1), rail, 3f, F(RC.RailTall), b.kit.wallNoClimb, true);
                // The plinth of a tall altar candlestick beside the steps (Dress.Altar puts it there). The spec's bishop
                // statues are left out: a robed figure in grey (a cone and a ball) reads as a chess pawn, and the upper
                // palace shows no pieces standing about.
                float x = s * (half + 1f), z = (s0 + s1) * .5f, stand = top - 1f;
                Block(b, "RC candlestick plinth " + n, x - .7f, x + .7f, deep, stand, z - .7f, z + .7f);
            }
            Slab(b, Names.Platform, -plat, plat, s1, z1, top);
            Block(b, "RC exit platform mass", -plat, plat, deep, top - SlabDeep, s1, z1);
            Rail(b, "RC exit platform rail W", -plat, -plat + rail, s1, z1, top);
            Rail(b, "RC exit platform rail E", plat - rail, plat, s1, z1, top);
            // The crown arch: two posts and a lintel (a picture); its crown and its velvet are the dresser's.
            float az = F(RC.ArchZ), ah = F(RC.ArchHalf), at = F(RC.ArchTall);
            Block(b, "RC crown arch W", -ah - .6f, -ah, top, top + at, az - .3f, az + .3f);
            Block(b, "RC crown arch E", ah, ah + .6f, top, top + at, az - .3f, az + .3f);
            Picture(b, "RC crown arch lintel", V(-ah - .6f, top + at, az - .3f), V(ah + .6f, top + at + .7f, az + .3f));
        }
    }
}
