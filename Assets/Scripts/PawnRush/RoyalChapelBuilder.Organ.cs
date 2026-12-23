using System.Collections.Generic;
using ChessFight.Gameplay;
using UnityEngine;
using RC = ChessFight.Network.RoyalChapelRules;
using Solid = ChessFight.PawnRush.YardKit.Solid;

namespace ChessFight.PawnRush
{
    // ④ The organ on the nave's west wall (R1131 v4, 12-23). Act 1, in its own frame (x north along its front, z into the wall): the
    // three ranks of rising pipes (ChapelPipe, kinematic bodies nobody climbs: square wooden pipes, a gilded mouth, a lip that
    // tells what it is about to do, a plume as it blows), the fillers at the ends of the short rank, the ledge behind and the
    // walk along their south side (CP3). Act 2, in the section's frame: six trumpets out of the case over the pit
    // (ChapelTrumpets: what is stood on is still, its picture trembles), the case they stick out of, the grille beyond the last.
    // What the organ looks like above that - its walnut front, the great tin pipes, its crown - is the dresser's (Dress.Nave).
    public static partial class RoyalChapelBuilder
    {
        static void Organ(CourseBuilder b, ChapelRound round)
        {
            RisingPipes(b, round);
            Trumpets(b, round);
        }

        static void RisingPipes(CourseBuilder b, ChapelRound round)
        {
            var o = Framed(b, Names.OrganFrame, RC.OrganFrame);
            float half = F(RC.PipesHalf), walk = F(RC.LedgeWalk), on = F(RC.LedgeOn), back = F(RC.LedgeOn + RC.LedgeDeep), top = F(RC.LedgeY), under = F(RC.NaveY) - SlabDeep;
            float deep = F(RC.PipeDeep), north = F(RC.NaveZ1 - RC.OrganZ), rail = F(RC.RailThick), over = top + F(RC.RailTall);
            for (int i = 0; i < RC.PipeCount; i++) Pipe(o, round, i);
            // The short rank's ends: too high to step onto from any pipe or from the ledge.
            float side = half - F(RC.PipeWide) * RC.PipeColumns[1] * .5f, gap = F(RC.PipeGap) * .5f;
            foreach (int s in new[] { -1, 1 })
                Block(o, "RC organ filler " + (s < 0 ? "S" : "N"), s < 0 ? -half : half - side + gap, s < 0 ? -half + side - gap : half, under, over, deep, deep * 2f);
            Block(o, "RC organ north end", half + gap, north, under, over, 0f, back);
            // The ledge and the walk, on their mass.
            Slab(o, Names.OrganLedge, -half - walk, half + gap, on, back, top);
            Slab(o, Names.OrganLedge + " walk", -half - walk, -half - gap, 0f, on, top);
            Block(o, "RC organ mass ledge", -half - walk, half + gap, under, top - SlabDeep, on + gap, back);
            Block(o, "RC organ mass walk", -half - walk, -half - gap, under, top - SlabDeep, 0f, on);
            // Rails: over the drop to the front, and between the walk and the pipes below it; to the south one leaps from between
            // the case and the front rail's corner.
            Rail(o, "RC organ rail E", -half - walk, -half - gap, 0f, rail, top);
            Rail(o, "RC organ rail N", -half - gap - rail, -half - gap, rail, on - .5f, top);
            float corner = F(RC.OrganX) - F(RC.TrumpetEnd(0)) - .5f;
            Rail(o, "RC organ rail S", -half - walk, -half - walk + rail, rail, corner, top);
        }

        // Pipe i: a body whose origin is the middle of its top; the solid, boards round it, a gilded mouth on its front, its lip (a
        // frame on its top: the cue) and the plume of its breath.
        static void Pipe(CourseBuilder o, ChapelRound round, int i)
        {
            int rank = RC.PipeRank(i);
            float wide = F(RC.PipeWide - RC.PipeGap), deep = F(RC.PipeDeep - RC.PipeGap), low = F(RC.PipeLowY(rank)), tall = low - F(RC.PipeFoot);
            var body = Body(o.parent, Names.Pipe(i));
            body.transform.localPosition = V(F(RC.PipeX(rank, RC.PipeColumn(i))), low, F(RC.PipeOn(rank)));
            var solid = YardKit.Box(body.transform, Names.Pipe(i) + " body", V(0f, -tall * .5f, 0f), V(wide, tall, deep), ChapelLook.WoodOwn, Solid.NoClimb);
            Walkable(solid);
            // Its top: a pale sheet a pawn stands on, round it a gilded edge, and on that the lip.
            var look = new ChapelMason(body.transform, Names.Pipe(i) + " look");
            look.Box(ChapelLook.Marble, V(-wide * .5f + .2f, -.02f, -deep * .5f + .2f), V(wide * .5f - .2f, .008f, deep * .5f - .2f));
            foreach (int s in new[] { -1, 1 })
            {
                look.Box(ChapelLook.Gold, V(s * (wide * .5f - .02f), -.09f, 0f), V(.05f, .2f, deep + .02f), Quaternion.identity);
                look.Box(ChapelLook.Gold, V(0f, -.09f, s * (deep * .5f - .02f)), V(wide + .02f, .2f, .05f), Quaternion.identity);
            }
            // The mouth: a gilded sheet on its front, a dark slot under it.
            var front = V(0f, 0f, -deep * .5f);
            var mouth = new List<Vector2> { new Vector2(-.55f, -1.15f), new Vector2(-.55f, -.75f), new Vector2(0f, -.35f), new Vector2(.55f, -.75f), new Vector2(.55f, -1.15f) };
            look.Fill(ChapelLook.Gold, front, Vector3.right, Vector3.back, mouth, .012f);
            look.Box(ChapelLook.VelvetDeep, front + V(0f, -1.27f, 0f), V(1.1f, .2f, .03f), Quaternion.identity);
            look.Raise();
            var lipMason = ChapelMesh.Frame("Cue pipe lip", wide - .02f, deep - .02f, .17f, .012f, .05f);
            var lip = Shape(body.transform, "Cue pipe lip " + i, lipMason, Vector3.zero, Solid.None, ChapelLook.CueGreen).GetComponent<Renderer>();
            lip.enabled = false;
            // Its breath: a puff that swells and curls as it goes up.
            var plume = Turned(body.transform, "Cue pipe breath " + i, Vector3.zero, Vector3.up, 18, new Vector2(.75f, .02f), new Vector2(.95f, .35f), new Vector2(.72f, .75f), new Vector2(1.08f, 1.25f), new Vector2(.8f, 1.7f), new Vector2(1.0f, 2.1f), new Vector2(.62f, 2.55f), new Vector2(0f, 2.75f));
            plume.enabled = false;
            body.gameObject.AddComponent<ChapelPipe>().Configure(round, i, lip, plume);
        }

        // A breath: a shape turned on an axis, white and half seen through.
        static Renderer Turned(Transform parent, string name, Vector3 at, Vector3 axis, int sides, params Vector2[] profile)
        {
            var root = new GameObject(name).transform;
            root.SetParent(parent, false);
            root.localPosition = at;
            var m = new ChapelMason(root, name);
            m.Lathe(Foam, Vector3.zero, axis, sides, profile);
            m.Raise();
            return root.GetComponentInChildren<Renderer>();
        }

        static void Trumpets(CourseBuilder b, ChapelRound round)
        {
            var root = Root(b, Names.Trumpets, Vector3.zero);
            float x0 = F(RC.TrumpetX0), wide = F(RC.TrumpetWide), thick = F(RC.TrumpetThick), wall = F(RC.NaveX0), z1 = F(RC.LedgeSouth), z0 = F(RC.GalleryZ1), under = F(RC.NaveY) - SlabDeep;
            // The case they come out of, along the wall from the walk to the gallery: too tall to leap onto.
            Block(b, "RC trumpet case", wall, x0, under, F(RC.GrilleTop), z0, z1);
            var horns = new Transform[RC.TrumpetCount];
            var blasts = new Renderer[RC.TrumpetCount];
            for (int k = 0; k < RC.TrumpetCount; k++)
            {
                int trumpet = k;
                float x1 = F(RC.TrumpetEnd(k)), top = F(RC.TrumpetTop(k)), z = F(RC.TrumpetZ(k)), run = x1 - x0;
                // Stood on: a still deck, unseen; what is seen trembles.
                Walkable(Unseen(Block(b, Names.Trumpet(k), x0, x1, top - thick, top, z - wide * .5f, z + wide * .5f)));
                var horn = Root(b, Names.Trumpet(k) + " horn", V(x0, top, z));
                horn.SetParent(root, true);
                horns[k] = horn;
                var look = new ChapelMason(horn, Names.Trumpet(k) + " look");
                look.Box(ChapelLook.Velvet, V(0f, -.12f, -wide * .5f + .07f), V(run - .06f, 0f, wide * .5f - .07f));
                foreach (int s in new[] { -1, 1 }) look.Box(ChapelLook.Gold, V(0f, -.2f, s * wide * .5f - (s > 0 ? .08f : 0f)), V(run, .015f, s * wide * .5f + (s > 0 ? 0f : .08f)));
                look.Box(ChapelLook.Gold, V(run - .08f, -.2f, -wide * .5f), V(run, .015f, wide * .5f));
                // The horn hangs under the deck, its bell at the end.
                look.Lathe(ChapelLook.Gold, V(-.2f, -.52f, 0f), Vector3.right, 16, new Vector2(.12f, 0f), new Vector2(.14f, run * .45f), new Vector2(.2f, run * .72f), new Vector2(.3f, run * .88f), new Vector2(.48f, run + .12f),
                           new Vector2(.62f, run + .32f), new Vector2(.62f, run + .32f), new Vector2(.5f, run + .2f), new Vector2(.12f, run * .8f));
                foreach (float at in new[] { .3f, 1.4f, 2.4f }) look.Lathe(ChapelLook.Gold, V(at, -.52f, 0f), Vector3.right, 12, new Vector2(.13f, 0f), new Vector2(.21f, .03f), new Vector2(.21f, .12f), new Vector2(.13f, .15f));
                look.Raise();
                // Two lamps at its end, where who leaps next looks.
                foreach (int s in new[] { -1, 1 })
                    ClockLamp(horn, "Cue trumpet " + k + (s < 0 ? "a" : "b"), V(run - .16f, .12f, s * (wide * .5f - .12f)), .24f, t => RC.TrumpetCue(t, round.Seed, trumpet));
                // Its blast: along the deck and out over the pit, in widening rings.
                blasts[k] = Turned(root, "Cue blast " + k, V(x0 + .2f, top + .3f, z), Vector3.right, 18, new Vector2(.22f, 0f), new Vector2(.42f, run * .3f), new Vector2(.34f, run * .5f), new Vector2(.6f, run * .8f), new Vector2(.5f, run + .1f),
                                   new Vector2(.95f, run + .8f), new Vector2(.8f, run + 1.15f), new Vector2(1.35f, run + 2f), new Vector2(1.1f, run + 2.3f));
                blasts[k].enabled = false;
            }
            root.gameObject.AddComponent<ChapelTrumpets>().Configure(round, horns, blasts);
            // Beyond the last trumpet: a grille from the gallery's edge out over the pit, so that nobody leaps past the gallery
            // onto the bridge of light; one sees through it.
            float g0 = F(RC.GrilleZ0), g1 = F(RC.GrilleZ1), gx0 = F(RC.GalleryX1), gx1 = F(RC.GrilleX1), high = F(RC.GrilleTop), sill = F(RC.GalleryY) - 1f;
            Unseen(Block(b, "RC organ grille", gx0, gx1, under, high, g0, g1));
            Lattice(b.parent, "RC organ grille bars", V((gx0 + gx1) * .5f, (sill + high) * .5f, (g0 + g1) * .5f), V(gx1 - gx0, high - sill, .1f), ChapelLook.Gold);
            b.Box("RC organ grille foot", V(gx0, under, g0), V(gx1, sill, g1), b.kit.wallNoClimb, false, false);
        }
    }
}
