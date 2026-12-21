using System.Collections.Generic;
using UnityEngine;
using RC = ChessFight.Network.RoyalChapelRules;
using Solid = ChessFight.PawnRush.YardKit.Solid;

namespace ChessFight.PawnRush
{
    // ⑤ The screen the organ stands on and the tribunes (R1131 v2, 12-22): the screen's two climbing stages (the only
    // climbable solids in the chapel: stone, no NoClimbSurface) with the ledge between and the rood loft on top; the speaking
    // pipes' lanes on both faces (their fronts, mouths and lamps, and each one's breath - a red band shown while it speaks,
    // ChapelPipes), the silent lanes at the ends; the organ's case behind the loft and the west tower beside it, both too
    // tall to leap or climb, so the loft's one way off is east over the east pier; the east walkway and the east tribune
    // down to bridge 1; the west tribune from bridge 1 up to its corner, where bridge 2 leaves.
    public static partial class RoyalChapelBuilder
    {
        static void PipeScreen(CourseBuilder b)
        {
            float half = F(RC.PipeHalf), z0 = F(RC.PipeWallZ), z2 = F(RC.PipeWallZ2), rood = F(RC.RoodZ1), caseZ1 = F(RC.OrganCaseZ1), deep = F(RC.DeepY);
            float ledge = F(RC.PipeLedgeY), top = F(RC.RoodY), caseTop = F(RC.OrganCaseTop), tower = F(RC.WestTowerX0), pier = F(RC.EastPierX1);
            // The two stages: climbable stone (Solid), each one's top a floor (the ledge, the rood loft).
            var stage0 = Part(b.parent, Names.Screen(0), V(0f, (deep + ledge) * .5f, (z0 + rood) * .5f), V(2f * half, ledge - deep, rood - z0), Solid.Solid);
            var stage1 = Part(b.parent, Names.Screen(1), V(0f, (ledge + top) * .5f, (z2 + rood) * .5f), V(2f * half, top - ledge, rood - z2), Solid.Solid);
            stage0.AddComponent<CourseFloor>();
            stage1.AddComponent<CourseFloor>();
            // The organ's case behind the loft, the west tower beside it, the east pier ending the ledge (never climbed).
            Block(b, "RC organ case", tower, pier, deep, caseTop, rood, caseZ1);
            Block(b, "RC west tower", tower, -half, deep, caseTop, z0, rood);
            FloorNC(b, "RC east pier", half, pier, deep, top, z0, rood);
            Pipes(b);
            // The organ's pipes over the loft, before its case (pictures): tallest in the middle.
            for (int i = 0; i < 15; i++)
            {
                float x = -7f + i, head = caseTop - 1f - Mathf.Abs(i - 7) * .7f;
                YardKit.Cylinder(b.parent, "RC organ case pipe", V(x, (top + head) * .5f + .3f, rood - .25f), Vector3.up, .42f, head - top - .6f, Grey, Solid.None);
            }
            Tribunes(b);
        }

        // The pipes' lanes on both stages: a pipe's front down its middle, its mouth, its lamp over the mouth, its breath; the
        // lanes' dividers (pictures, a hand's breadth proud of the face) - and the silent lanes' plain stone at the ends.
        static void Pipes(CourseBuilder b)
        {
            var pipes = Root(b, Names.Pipes, Vector3.zero).gameObject.AddComponent<ChapelPipes>();
            var breaths = new Renderer[RC.PipeStages * RC.PipeLanes];
            float lane = F(RC.LaneWide), band = F(RC.GustHalf);
            for (int s = 0; s < RC.PipeStages; s++)
            {
                int stage = s;
                float face = F(RC.StageFace(s)), foot = F(RC.StageFoot(s)), top = F(RC.StageTop(s)), mouth = F(RC.MouthY[s]);
                for (int i = 0; i <= RC.PipeLanes; i++)
                    Picture(b, "RC pipe lane line", V(F(-RC.SoundingHalf) + lane * i - .06f, foot + .05f, face - .04f), V(F(-RC.SoundingHalf) + lane * i + .06f, top - .05f, face));
                for (int l = 0; l < RC.PipeLanes; l++)
                {
                    int ln = l;
                    float x = F(RC.LaneX(l));
                    Picture(b, "RC pipe " + s + "-" + l, V(x - .45f, foot + .2f, face - .05f), V(x + .45f, top - .2f, face));
                    Picture(b, "RC pipe mouth " + s + "-" + l, V(x - .5f, mouth - .15f, face - .1f), V(x + .5f, mouth + .15f, face));
                    var breath = YardKit.Box(pipes.transform, "Cue breath " + s + "-" + l, V(x, mouth, face - .07f), V(lane - .3f, 2f * band, .04f), RoyalVaultLook.CueRed, Solid.None);
                    breaths[s * RC.PipeLanes + l] = breath.GetComponent<Renderer>();
                    ClockLamp(pipes.transform, "Cue pipe " + s + "-" + l, V(x, mouth + band + .35f, face - .15f), .35f, t => RC.PipeCue(t, stage, ln));
                }
            }
            pipes.Configure(breaths);
        }

        // The east walkway and the east tribune; the west tribune and its corner landing. Each a slab at TribuneY against the
        // hall's wall, with a balustrade on its open side but where a bridge or the walkway joins it.
        static void Tribunes(CourseBuilder b)
        {
            float y = F(RC.TribuneY), wall = F(RC.HallHalf), inn = F(RC.TribuneIn), rail = F(RC.RailThick), z0 = F(RC.TribuneZ0), z1 = F(RC.PipeWallZ);
            float rood = F(RC.RoodZ1), pier = F(RC.EastPierX1), half = F(RC.PipeHalf), bridgeN = F(RC.BridgeZ0[0] + RC.BridgeHalf);
            float w1 = F(RC.WestTribuneZ1), cx = F(RC.WestCornerX1), cz = F(RC.WestCornerZ0);
            // East: the walkway from the pier to the wall, the tribune south from it to bridge 1.
            Slab(b, Names.EastWalkway, pier, wall, z1, rood, y);
            Rail(b, "RC east walkway rail N", half, wall, rood - rail, rood, y);
            Rail(b, "RC east walkway rail S", half, inn, z1, z1 + rail, y);
            Slab(b, Names.EastTribune, inn, wall, z0, z1, y);
            Rail(b, "RC east tribune rail", inn, inn + rail, bridgeN, z1, y);
            Rail(b, "RC east tribune rail S", inn, wall, z0 - rail, z0, y);
            // West: the tribune north from bridge 1, its corner landing reaching in, bridge 2 leaving it north-east.
            Slab(b, Names.WestTribune, -wall, -inn, z0, w1, y);
            Slab(b, "RC west tribune corner", -inn, cx, cz, w1, y);
            Rail(b, "RC west tribune rail", -inn - rail, -inn, bridgeN, cz, y);
            Rail(b, "RC west tribune rail S", -wall, -inn, z0 - rail, z0, y);
            Rail(b, "RC west tribune corner rail S", -inn, cx, cz, cz + rail, y);
            RC.BridgePoint(1, 0, -RC.BridgeHalf, out double wx, out _, out _);
            RC.BridgePoint(1, 0, RC.BridgeHalf, out _, out _, out double ez);
            Rail(b, "RC west tribune corner rail N", -wall, F(wx) - .4f, w1 - rail, w1, y);
            Rail(b, "RC west tribune corner rail E", cx - rail, cx, cz + rail, F(ez) - .4f, y);
            // The tribunes' fronts under their slabs, down to a cornice (pictures).
            foreach (int s in new[] { -1, 1 })
            {
                float zA = s > 0 ? z0 : z0, zB = s > 0 ? z1 : w1;
                Picture(b, "RC tribune front", V(s > 0 ? inn : -inn - .25f, y - 2.2f, zA), V(s > 0 ? inn + .25f : -inn, y - SlabDeep, zB));
            }
        }
    }
}
