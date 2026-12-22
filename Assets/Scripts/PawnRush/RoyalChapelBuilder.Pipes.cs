using System.Collections.Generic;
using UnityEngine;
using RC = ChessFight.Network.RoyalChapelRules;
using Solid = ChessFight.PawnRush.YardKit.Solid;

namespace ChessFight.PawnRush
{
    // ④ The organ on the nave's west wall (R1131 v2, 12-22; v3 12-23: moved here from the rood screen, in a frame turned to it:
    // x north along its face, z into the wall): its two climbing stages (with the font's dishes the only climbable solids in
    // the chapel: stone, no NoClimbSurface) with the ledge between, its top the west gallery's north end; the speaking pipes'
    // lanes on both faces (their fronts, mouths and lamps, and each one's breath - a red band shown while it speaks,
    // ChapelPipes), the silent lanes at the ends; a tower at either end, too tall to leap or climb; the great pipes on the wall
    // over it (pictures).
    public static partial class RoyalChapelBuilder
    {
        static void Organ(CourseBuilder b)
        {
            float half = F(RC.PipeHalf), nave = F(RC.NaveY), ledge = F(RC.PipeLedgeY), deep = F(RC.PipeLedgeDeep), top = F(RC.GalleryY), wall = F(RC.OrganX - RC.NaveX0);
            float wide = F(RC.TowerWide), head = F(RC.TowerTop), roof = F(RC.ShellTop);
            var o = Framed(b, Names.OrganFrame, RC.OrganFrame);
            // The two stages: climbable stone (Solid), each one's top a floor (the ledge, the gallery's end).
            Part(o.parent, Names.Organ(0), V(0f, (nave + ledge) * .5f, wall * .5f), V(2f * half, ledge - nave, wall), Solid.Solid).AddComponent<CourseFloor>();
            Part(o.parent, Names.Organ(1), V(0f, (ledge + top) * .5f, (deep + wall) * .5f), V(2f * half, top - ledge, wall - deep), Solid.Solid).AddComponent<CourseFloor>();
            // The towers: the south one ends the ledge and stands beside the gallery, the north one closes the gallery too.
            Block(o, "RC organ tower S", -half - wide, -half, nave, head, -F(RC.TowerOut), deep);
            Block(o, "RC organ tower N", half, half + wide, nave, head, -F(RC.TowerOut), wall);
            foreach (int s in new[] { -1, 1 })
                for (int i = 0; i < 2; i++)
                    YardKit.Cylinder(o.parent, "RC organ tower pipe", V(s * (half + .4f + .7f * i), head + 1.2f + .5f * i, deep * .5f - .1f), Vector3.up, .5f, 3f + i, Grey, Solid.None);
            Pipes(o);
            // The great pipes against the wall over the gallery (pictures), tallest at the ends.
            for (int i = 0; i < 17; i++)
            {
                float x = (i - 8) * .78f, tall = 6f + Mathf.Abs(i - 8) * 1.15f;
                YardKit.Cylinder(o.parent, "RC organ great pipe", V(x, top + 3.2f + tall * .5f, wall - .35f), Vector3.up, .56f, tall, Grey, Solid.None);
            }
            Picture(o, "RC organ case", V(-half, top + 2.6f, wall - .8f), V(half, top + 3.2f, wall));
            Picture(o, "RC organ cornice", V(-half - wide, roof - 4f, wall - .5f), V(half + wide, roof - 3.4f, wall));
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
    }
}
