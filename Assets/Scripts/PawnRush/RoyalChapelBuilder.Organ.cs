using System.Collections.Generic;
using ChessFight.Gameplay;
using UnityEngine;
using RC = ChessFight.Network.RoyalChapelRules;
using Solid = ChessFight.PawnRush.YardKit.Solid;

namespace ChessFight.PawnRush
{
    // ④ The organ on the nave's west wall (R1131 v4, 12-23; act 1 anew in v5, 12-24). Act 1, in its own frame (x north along its front, z
    // into the wall): three keyboards of eight white keys, black ones on five of them (ChapelKey, kinematic bodies nobody climbs:
    // tall wooden bodies under ivory tops), what they tell - amber on the key about to sound, green round the one that is down and an
    // arrow up over it (ChapelKeyboards) -, between them the strips that never move, the case's cheeks at both ends, the ledge behind and the walk along their south side
    // (CP4). Act 2, in the section's frame: six trumpets out of the case over the pit (ChapelTrumpets: what is stood on is still,
    // its picture trembles), the case they stick out of, the grille beyond the last. What the organ looks like above that - its
    // walnut front, its stops, the great tin pipes, its crown - is the dresser's (DressOrgan).
    public static partial class RoyalChapelBuilder
    {
        static void Organ(CourseBuilder b, ChapelRound round)
        {
            Keyboards(b, round);
            Trumpets(b, round);
        }

        // A cheek of the case stands this much over the keyboard beside it: higher than a jump.
        const float CheekOver = .95f;

        static void Keyboards(CourseBuilder b, ChapelRound round)
        {
            var o = Framed(b, Names.OrganFrame, RC.OrganFrame);
            float half = F(RC.OrganHalf), walk = F(RC.LedgeWalk), walkOn = F(RC.WalkOn), back = F(RC.LedgeOn + RC.LedgeDeep), top = F(RC.LedgeY), under = F(RC.NaveY) - SlabDeep;
            float deep = F(RC.KeyDeep), gap = F(RC.KeyGap) * .5f, north = F(RC.NaveZ1 - RC.OrganZ), rail = F(RC.RailThick), edge = F(RC.StripOn(RC.KeyboardCount - 1));
            var next = new Renderer[RC.AllKeys];
            var down = new Renderer[RC.AllKeys];
            for (int i = 0; i < RC.AllKeys; i++) Key(o, round, i, out next[i], out down[i]);
            // The case's cheeks: to the north, rising with the keyboards, to the nave's wall; to the south, before the walk.
            for (int m = 0; m < RC.KeyboardCount; m++)
            {
                bool last = m == RC.KeyboardCount - 1;
                Block(o, "RC organ cheek N " + m, half + gap, north, under, last ? top + F(RC.RailTall) : F(RC.KeyRestY(m)) + CheekOver, m * deep, last ? back : (m + 1) * deep);
            }
            Block(o, "RC organ cheek S", -half - walk, -half - gap, under, F(RC.KeyRestY(0)) + CheekOver, 0f, walkOn);
            // What never moves: a strip between a keyboard and the next one, level with its keys at rest; behind the last one the
            // ledge, and the walk, on their mass.
            for (int m = 0; m + 1 < RC.KeyboardCount; m++)
                Walkable(Block(o, Names.OrganStrip + " " + m, -half - gap, half + gap, under, F(RC.KeyRestY(m)), F(RC.StripOn(m)), (m + 1) * deep));
            Slab(o, Names.OrganLedge, -half - walk, half + gap, edge, back, top);
            Slab(o, Names.OrganLedge + " walk", -half - walk, -half - gap, walkOn, edge, top);
            Block(o, "RC organ mass ledge", -half - walk, half + gap, under, top - SlabDeep, edge + gap, back);
            Block(o, "RC organ mass walk", -half - walk, -half - gap, under, top - SlabDeep, walkOn, edge);
            // Rails: over the drop to the front, and between the walk and the two lower keyboards (the highest is level with it); to
            // the south one leaps from between the case and the front rail's corner.
            Rail(o, "RC organ rail E", -half - walk, -half - gap, walkOn, walkOn + rail, top);
            Rail(o, "RC organ rail N", -half - gap - rail, -half - gap, walkOn + rail, 2f * deep + .3f, top);
            float corner = F(RC.OrganX) - F(RC.TrumpetEnd(0)) - .5f;
            Rail(o, "RC organ rail S", -half - walk, -half - walk + rail, walkOn + rail, corner, top);
            // The great pipe over each place of the keyboards, once more in green.
            var pipes = new Renderer[RC.KeyCount];
            for (int k = 0; k < pipes.Length; k++)
            {
                KeyPipe(k, out var foot, out float tall, out float r);
                var look = new GameObject("Cue organ pipe " + k).transform;
                look.SetParent(b.parent, false);
                var m = new ChapelMason(look, "Cue organ pipe " + k);
                m.Lathe(ChapelLook.CueGreen, foot, Vector3.up, 12, new Vector2(r * .27f, 0f), new Vector2(r * 1.05f, r * 3f), new Vector2(r * 1.05f, tall - r * 1.3f));
                m.Raise();
                pipes[k] = look.GetComponentInChildren<Renderer>();
                pipes[k].enabled = false;
            }
            o.parent.gameObject.AddComponent<ChapelKeyboards>().Configure(round, next, down, pipes);
        }

        // Key i: a body whose origin is the middle of its top: ivory over a tall wooden body, a black key on it where it has one; what tells
        // that it is about to go down (its front framed in amber with an arrow down, its top framed), and that it is down (its top
        // framed in green, on the wall behind it a green frame and an arrow up).
        static void Key(CourseBuilder o, ChapelRound round, int i, out Renderer next, out Renderer down)
        {
            int board = RC.KeyBoard(i), place = RC.KeyPlace(i);
            float x = F(RC.KeyWide - RC.KeyGap) * .5f, z = F(RC.KeyLong - RC.KeyGap) * .5f, tall = F(RC.KeyLowY(board) - RC.KeyFoot), lift = F(RC.KeyLift);
            const float ivory = .42f;
            var body = Body(o.parent, Names.Key(i));
            body.transform.localPosition = V(F(RC.KeyX(place)), F(RC.KeyRestY(board)), F(RC.KeyOn(board)));
            Walkable(Unseen(YardKit.Box(body.transform, Names.Key(i) + " body", V(0f, -tall * .5f, 0f), V(2f * x, tall, 2f * z), Grey, Solid.NoClimb)));
            var look = new ChapelMason(body.transform, Names.Key(i) + " look");
            look.Box(ChapelLook.Ivory, V(-x, -ivory, -z), V(x, 0f, z));
            look.Box(ChapelLook.WoodOwn, V(-x, -tall, -z), V(x, -ivory, z));
            look.Box(ChapelLook.Gold, V(-x + .1f, -lift + .26f, -z - .015f), V(x - .1f, -lift + .33f, -z));
            if (RC.KeyBlack(place))
            {
                float bx1 = x - .04f, bx0 = bx1 - F(RC.BlackWide), bz1 = z - .02f, bz0 = bz1 - F(RC.BlackDeep), high = F(RC.BlackTall);
                Walkable(Unseen(YardKit.Box(body.transform, Names.Key(i) + " black", V((bx0 + bx1) * .5f, high * .5f, (bz0 + bz1) * .5f), V(bx1 - bx0, high, bz1 - bz0), Grey, Solid.NoClimb)));
                look.Box(ChapelLook.Ebony, V(bx0, 0f, bz0), V(bx1, high - .04f, bz1));
                look.Box(ChapelLook.Ebony, V(bx0 + .03f, high - .04f, bz0 + .05f), V(bx1 - .03f, high, bz1));
            }
            look.Raise();
            // About to go down.
            var amber = Told(body.transform, "Cue key next " + i, ChapelLook.CueAmber, m =>
            {
                float f = -z - .02f;
                m.Box(ChapelLook.CueAmber, V(-x, -ivory, f), V(x, -.01f, -z));
                foreach (int s in new[] { -1, 1 }) m.Box(ChapelLook.CueAmber, V(s > 0 ? x - .1f : -x, -lift + .04f, f), V(s > 0 ? x : -x + .1f, -ivory, -z));
                m.Box(ChapelLook.CueAmber, V(-x, -lift + .04f, f), V(x, -lift + .14f, -z));
                Arrow(m, ChapelLook.CueAmber, V(0f, -lift * .56f, f), Vector3.right, Vector3.back, -1f, .5f);
                Border(m, ChapelLook.CueAmber, x, z, .11f, .022f);
            });
            // Down: step on.
            var green = Told(body.transform, "Cue key down " + i, ChapelLook.CueGreen, m =>
            {
                float w = z - .012f, high = lift - ivory - .05f;
                Border(m, ChapelLook.CueGreen, x, z, .13f, .024f);
                foreach (int s in new[] { -1, 1 }) m.Box(ChapelLook.CueGreen, V(s > 0 ? x - .08f : -x, 0f, w), V(s > 0 ? x : -x + .08f, high, z));
                m.Box(ChapelLook.CueGreen, V(-x, high - .08f, w), V(x, high, z));
                Arrow(m, ChapelLook.CueGreen, V(0f, lift * .47f, w), Vector3.right, Vector3.back, 1f, .5f);
            });
            next = amber;
            down = green;
            body.gameObject.AddComponent<ChapelKey>().Configure(round, i);
        }

        // One of a device's tellings: its shapes in one material, out of sight until it is told.
        static Renderer Told(Transform parent, string name, Material material, System.Action<ChapelMason> shape)
        {
            var root = new GameObject(name).transform;
            root.SetParent(parent, false);
            var m = new ChapelMason(root, name);
            shape(m);
            m.Raise();
            var look = root.GetComponentInChildren<Renderer>();
            look.enabled = false;
            return look;
        }

        // A border `bar` wide round a level top, half its size x by z, `high` over it.
        static void Border(ChapelMason m, Material material, float x, float z, float bar, float high)
        {
            m.Box(material, V(-x, .002f, -z), V(x, high, -z + bar));
            m.Box(material, V(-x, .002f, z - bar), V(x, high, z));
            m.Box(material, V(-x, .002f, -z + bar), V(-x + bar, high, z - bar));
            m.Box(material, V(x - bar, .002f, -z + bar), V(x, high, z - bar));
        }

        // An arrow on a wall that faces `outward`, up (1) or down (-1), `size` from its middle to its tip.
        static void Arrow(ChapelMason m, Material material, Vector3 at, Vector3 right, Vector3 outward, float up, float size)
        {
            Vector3 Put(float x, float y) => at + right * x * size + Vector3.up * y * up * size + outward * .004f;
            Vector3 tip = Put(0f, 1f), l = Put(-.72f, .1f), r = Put(.72f, .1f), a = Put(-.28f, .1f), b = Put(.28f, .1f), c = Put(.28f, -.8f), d = Put(-.28f, -.8f);
            // Seen from outside the way the clock goes, whichever way it points.
            if (up > 0f) { m.Face(material, l, tip, r); m.Face(material, d, a, b, c); }
            else { m.Face(material, r, tip, l); m.Face(material, a, d, c, b); }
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
