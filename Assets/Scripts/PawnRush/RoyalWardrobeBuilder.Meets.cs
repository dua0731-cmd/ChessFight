using ChessFight.Gameplay;
using UnityEngine;
using R = ChessFight.Network.RoyalWardrobeRules;
using Solid = ChessFight.PawnRush.YardKit.Solid;

namespace ChessFight.PawnRush
{
    // Where the royal wardrobe's two lanes meet (R1202, the user's pick of 12-27, "사이마다 만나기"; the places and the timing are
    // RoyalWardrobeRules.Meets.cs): between the first chests and the second a dressing table's round tray in the hall's middle,
    // with hat boxes to jump onto it and off it and two scent bottles on it (WardrobeScent); between the second chests and the
    // third a jewel cushion, with a rolling scepter onto it from either lane and hat boxes off it.
    //
    // Dressed since 2026-12-29 (the user: the structure stays as it is, dress only what is still grey): the hat boxes wear the
    // models they had, the rest its own (dressing.txt; ArtSource/PawnRush/RoyalWardrobe/join/meets.py, which has these sizes too -
    // change both). The chests' models still have the notches the old scepters lay in: a board covers each (Cover), the floor's
    // collider under it is whole.
    public static partial class RoyalWardrobeBuilder
    {
        public static partial class Names
        {
            // Hat box `pad` of RoyalWardrobeRules.PadX.
            public static string Pad(int pad) => "RW hat box " + (pad + 1);
            public const string Tray = "RW tray", Cushion = "RW cushion", Scent = "RW scent", ScentMist = "RW scent mist";
            public static string Porch(int lane) => Chest(lane, 1) + " porch";
            public static string Bottle(int bottle) => "RW scent bottle " + Side(bottle == 0 ? R.SideWest : R.SideEast);
            public static string Bulb(int bottle) => "RW scent bulb " + Side(bottle == 0 ? R.SideWest : R.SideEast);
        }

        // How thick the tray and the cushion are; how far a board over an old notch stands proud of the floor, and how far down it
        // closes the notch (a picture); how
        // long those notches are in the chests' models (at a second chest's north end, at a third chest's south end).
        const float TrayThick = .4f, CushionThick = .8f, CoverProud = .02f, CoverDeep = 1.6f, OldNotch = 1f, OldPit = 2.45f;

        static void Meets(CourseBuilder b)
        {
            HatBoxes(b);
            Tray(b);
            Scents(b);
            Cushion(b);
            for (int lane = 0; lane < R.Lanes; lane++)
            {
                Porch(b, lane);
                Scepter(b, lane);
                float mid = F(R.LaneMid(lane)), door = F(R.DoorHalf), pit = F(R.ThirdDoor), out1 = F(R.ChestZ1[lane][1]), in3 = F(R.ChestZ0[lane][2]);
                Cover(b, mid - door, mid + door, out1 - OldNotch, out1);
                Cover(b, mid - pit, mid + pit, in3, in3 + OldPit);
            }
        }

        static void Cover(CourseBuilder b, float x0, float x1, float z0, float z1) =>
            Picture(b, "RW notch cover", V(x0, F(R.ChestY) - CoverDeep, z0), V(x1, F(R.ChestY) + CoverProud, z1));

        // ------------------------------------------------------------------ the hat boxes

        // Round hat boxes on stands (R1101): the lid walked on, the box under it, a stand narrower than both down to the hall's
        // floor - whoever misses a lid falls past it all.
        static void HatBoxes(CourseBuilder b)
        {
            float y = F(R.ChestY), r = F(R.PadRadius), ground = F(R.Ground), lid = .22f, box = .8f;
            for (int k = 0; k < R.PadCount; k++)
            {
                float x = F(R.PadX[k]), z = F(R.PadZ[k]);
                string name = Names.Pad(k);
                Round(b, name, x, z, r, y, lid);
                b.Cylinder(name + " box", V(x, y - lid - box, z), r * 2f - .16f, box, b.kit.wallNoClimb, true, true);
                b.Cylinder(name + " stand", V(x, ground, z), .5f, y - lid - box - ground, b.kit.wallNoClimb, true, true);
                b.Cylinder(name + " foot", V(x, ground, z), 1.3f, .3f, Grey, false);
                // Pictures: the lid's rim over the box, a ribbon round the box, its bow on the box's side toward the hall's wall.
                YardKit.Ring(b.parent, "RW hat box rim", V(x, y - lid * .5f, z), Vector3.up, r - .02f, .06f, lid + .04f, 28, Grey, Solid.None);
                YardKit.Ring(b.parent, "RW hat box ribbon", V(x, y - lid - box * .5f, z), Vector3.up, r - .1f, .05f, .16f, 28, Grey, Solid.None);
                int out1 = x < 0f ? -1 : 1;
                YardKit.Ball(b.parent, "RW hat box bow", V(x + out1 * (r - .05f), y - lid - box * .5f, z), .26f, Grey, Solid.None);
                foreach (int s in Sides)
                    YardKit.Ball(b.parent, "RW hat box bow", V(x + out1 * (r - .05f), y - lid - box * .5f + .12f, z + s * .2f), .22f, Grey, Solid.None);
            }
        }

        // ------------------------------------------------------------------ the tray

        // A dressing table's tray on one turned leg, a drop all round and no railing; in its middle a powder jar, which one
        // runs round.
        static void Tray(CourseBuilder b)
        {
            float y = F(R.ChestY), z = F(R.VanityZ), r = F(R.VanityRadius), ground = F(R.Ground), jar = F(R.JarRadius), tall = F(R.JarTall);
            Round(b, Names.Tray, 0f, z, r, y, TrayThick);
            Leg(b, Names.Tray, z, 2.2f, y - TrayThick, ground);
            // Its rim is drawn round its side, level with it (nothing to trip over), beads hang from it.
            YardKit.Ring(b.parent, "RW tray rim", V(0f, y - TrayThick * .5f - .02f, z), Vector3.up, r + .02f, .12f, TrayThick, 48, Grey, Solid.None);
            for (int i = 0; i < 32; i++)
            {
                float a = 2f * Mathf.PI * i / 32;
                YardKit.Ball(b.parent, "RW tray bead", V(Mathf.Sin(a) * r, y - TrayThick - .1f, z + Mathf.Cos(a) * r), .22f, Grey, Solid.None);
            }
            b.Cylinder("RW tray jar", V(0f, y, z), jar * 2f, tall * .7f, b.kit.wallNoClimb, true, true);
            LookThrough(b.Cylinder("RW tray jar lid", V(0f, y + tall * .7f, z), jar * 2f + .14f, tall * .3f, b.kit.wallNoClimb, true, true));
            YardKit.Ball(b.parent, "RW tray jar knob", V(0f, y + tall + .12f, z), .3f, Grey, Solid.None);
        }

        // A turned leg from the hall's floor to under a round top: a foot, a shaft too thin to stand in anyone's way, a flare.
        static void Leg(CourseBuilder b, string name, float z, float flare, float top, float ground)
        {
            b.Cylinder(name + " foot", V(0f, ground, z), 2f, .35f, Grey, false);
            b.Cylinder(name + " leg", V(0f, ground, z), .9f, top - ground - .6f, b.kit.wallNoClimb, true, true);
            b.Cylinder(name + " leg knop", V(0f, ground + (top - ground) * .55f, z), 1.4f, .5f, Grey, false);
            b.Cylinder(name + " leg flare", V(0f, top - .6f, z), flare, .6f, b.kit.wallNoClimb, true, true);
        }

        // The two scent bottles: a round flask with its nozzle toward the hat boxes that lead off the tray on its side, and
        // behind it, on a hose, the rubber bulb.
        static void Scents(CourseBuilder b)
        {
            var root = Root(b, Names.Scent, Vector3.zero);
            var bulbs = new Transform[R.BottleCount];
            var bodies = new Transform[R.BottleCount];
            var mists = new Transform[R.BottleCount];
            float y = F(R.ChestY), wide = F(R.BottleRadius) * 2f, tall = F(R.BottleTall), nozzle = F(R.NozzleUp), up = F(R.BulbUp), back = F(R.BulbBack), bulb = F(R.BulbRadius) * 2f;
            for (int i = 0; i < R.BottleCount; i++)
            {
                var bottle = b.Group(Names.Bottle(i), root);
                bottle.localPosition = V(F(R.BottleX[i]), y, F(R.BottleZ));
                bottle.localRotation = Quaternion.Euler(0f, F(R.BottleYaw[i]), 0f);
                // What stops a pawn stands still; what is seen of it swells.
                Unseen(YardKit.Cylinder(bottle, Names.Bottle(i) + " solid", V(0f, tall * .5f, 0f), Vector3.up, wide, tall, Grey, Solid.NoClimb));
                var body = bodies[i] = b.Group("RW scent body", bottle);
                YardKit.Cylinder(body, "RW scent flask", V(0f, tall * .3f, 0f), Vector3.up, wide, tall * .6f, Grey, Solid.None);
                YardKit.Ball(body, "RW scent flask shoulder", V(0f, tall * .58f, 0f), wide * .94f, Grey, Solid.None);
                YardKit.Cylinder(body, "RW scent head", V(0f, tall * .92f, 0f), Vector3.up, .3f, tall * .2f, Grey, Solid.None);
                YardKit.Ball(body, "RW scent stopper", V(0f, tall * 1.08f, 0f), .24f, Grey, Solid.None);
                YardKit.Cylinder(bottle, "RW scent nozzle", V(0f, nozzle, wide * .5f + .1f), Vector3.forward, .18f, .36f, Grey, Solid.None);
                YardKit.Ring(bottle, "RW scent nozzle ring", V(0f, nozzle, wide * .5f + .28f), Vector3.forward, .13f, .07f, .08f, 16, Grey, Solid.None);
                // The hose, and the bulb: the ball that stops a pawn still, the one that is seen squeezed.
                YardKit.Cylinder(bottle, "RW scent hose", V(0f, up, -(wide * .5f + back) * .5f), Vector3.forward, .12f, back - wide * .5f, Grey, Solid.None);
                Unseen(YardKit.Ball(bottle, Names.Bulb(i) + " solid", V(0f, up, -back), bulb * .7f, Grey, Solid.NoClimb));
                var ball = bulbs[i] = b.Group(Names.Bulb(i), bottle);
                ball.localPosition = V(0f, up, -back);
                YardKit.Ball(ball, "RW scent bulb ball", Vector3.zero, bulb, Grey, Solid.None);
                YardKit.Ring(ball, "RW scent bulb band", Vector3.zero, Vector3.forward, bulb * .5f, .06f, .08f, 20, Grey, Solid.None);
                var mist = mists[i] = b.Group(Names.ScentMist, bottle);
                mist.localPosition = V(0f, nozzle, wide * .5f + .3f);
                Mist(mist, F(R.ScentReach) - wide * .5f - .3f);
                mist.gameObject.SetActive(false);
            }
            root.gameObject.AddComponent<WardrobeScent>().Configure(b.parent, bulbs, bodies, mists);
        }

        // A puff (pictures): balls that grow as they fan out over all it reaches, from the nozzle at the origin along z.
        static void Mist(Transform mist, float reach)
        {
            float half = Mathf.Tan(F(R.ScentHalf) * Mathf.Deg2Rad);
            for (int ring = 1; ring <= 7; ring++)
            {
                float z = reach * ring / 7.3f, wide = .15f + z * half * .85f;
                int n = 1 + ring;
                for (int i = 0; i < n; i++)
                {
                    float x = n == 1 ? 0f : Mathf.Lerp(-wide, wide, i / (n - 1f)), h = ((ring + i) % 3 - 1) * (.12f + .045f * z);
                    var ball = YardKit.Ball(mist, "RW scent drop", V(x, h, z + (i % 2) * .25f), .14f + .055f * z, Grey, Solid.None);
                    Shadowless(ball);
                }
            }
        }

        // ------------------------------------------------------------------ the cushion

        // A jewel cushion on a leg of its own: its top is flat where one stands, its side bulges, a tassel at each quarter.
        static void Cushion(CourseBuilder b)
        {
            float y = F(R.ChestY), z = F(R.CushionZ), r = F(R.CushionRadius), ground = F(R.Ground);
            Round(b, Names.Cushion, 0f, z, r, y, CushionThick);
            Leg(b, Names.Cushion, z, 1.8f, y - CushionThick, ground);
            YardKit.Ring(b.parent, "RW cushion side", V(0f, y - CushionThick * .5f - .02f, z), Vector3.up, r + .02f, .3f, CushionThick * .7f, 40, Grey, Solid.None);
            YardKit.Ring(b.parent, "RW cushion cord", V(0f, y - CushionThick * .5f, z), Vector3.up, r + .18f, .12f, .12f, 40, Grey, Solid.None);
            for (int i = 0; i < 4; i++)
            {
                float a = Mathf.PI * (.25f + .5f * i), x = Mathf.Sin(a) * (r + .2f), at = z + Mathf.Cos(a) * (r + .2f);
                YardKit.Ball(b.parent, "RW cushion tassel knot", V(x, y - CushionThick * .6f, at), .34f, Grey, Solid.None);
                YardKit.Cylinder(b.parent, "RW cushion tassel", V(x, y - CushionThick * .6f - .55f, at), Vector3.up, .26f, .9f, Grey, Solid.None);
            }
        }

        // ------------------------------------------------------------------ from the second chests onto the cushion

        // The porch north of a second chest, a drawer drawn out of its end: railed on its outer side and to the north, open
        // where the scepter lies.
        static void Porch(CourseBuilder b, int lane)
        {
            int side = R.LaneSide(lane);
            float mid = F(R.LaneMid(lane)), y = F(R.ChestY), z0 = F(R.ChestZ1[lane][1]), z1 = z0 + F(R.PorchDeep), outer = mid + side * F(R.PorchOut), inner = mid - side * F(R.PorchIn),
                  x0 = Mathf.Min(outer, inner), x1 = Mathf.Max(outer, inner), thick = F(R.RailThick), rim = y + F(R.ChestRim), under = y - F(R.PorchThick);
            string name = Names.Porch(lane);
            FloorNC(b, name, x0, x1, under, y, z0, z1);
            float ox0 = side < 0 ? x0 : x1 - thick;
            Unseen(Block(b, name + " rail side", ox0, ox0 + thick, y, rim, z0, z1));
            Balustrade(b, name + " rail side", ox0, ox0 + thick, y, rim, z0, z1);
            float nx0 = side < 0 ? x0 + thick : x0, nx1 = side < 0 ? x1 : x1 - thick;
            Unseen(Block(b, name + " rail N", nx0, nx1, y, rim, z1, z1 + thick));
            Balustrade(b, name + " rail N", nx0, nx1, y, rim, z1, z1 + thick);
            // Two brackets under it, back to the chest (pictures).
            foreach (float x in new[] { x0 + .35f, x1 - .35f })
                YardKit.Slab(b.parent, name + " bracket", V(x, under - 1.3f, z0), V(x, under, z1 - .3f), .22f, .22f, Grey, Solid.None);
        }

        // The scepter: a round shaft from the porch into the cushion that rolls about its own line; its far end is round.
        static void Scepter(CourseBuilder b, int lane)
        {
            float radius = F(R.ScepterRadius), length = F(R.ScepterLong(lane)), y = F(R.ChestY), turned = F(R.ScepterYaw(lane));
            var scepter = Root(b, Names.Scepter(lane), V(F(R.ScepterX(lane, R.ScepterLong(lane) / 2)), F(R.ScepterY), F(R.ScepterZ(lane, R.ScepterLong(lane) / 2))), turned);
            scepter.gameObject.AddComponent<WardrobeMover>().Configure(null, t => Quaternion.Euler(0f, 0f, F(R.ScepterRoll(lane, t))));
            Walkable(YardKit.Cylinder(scepter, Names.ScepterShaft, Vector3.zero, Vector3.forward, radius * 2f, length, Grey, Solid.NoClimb));
            Walkable(YardKit.Ball(scepter, Names.ScepterOrb, V(0f, 0f, length * .5f), radius * 2f, Grey, Solid.NoClimb));
            // Ribs along it, rings round it and gems on it: they show which way it rolls.
            for (int k = 0; k < 6; k++)
            {
                var turn = Quaternion.Euler(0f, 0f, 60f * k);
                YardKit.Box(scepter, "RW scepter rib", turn * V(0f, radius - .01f, 0f), V(.12f, .07f, length), Grey, Solid.None, turn);
                for (int g = 0; g < 3; g++)
                    YardKit.Ball(scepter, "RW scepter gem", turn * V(0f, radius, -length * .5f + length * (g + (k % 2 == 0 ? .35f : .85f)) / 3f), .2f, Grey, Solid.None);
            }
            for (int g = 0; g <= 2; g++)
                YardKit.Ring(scepter, "RW scepter ring", V(0f, 0f, -length * .5f + .3f + (length - 1.4f) * g / 2f), Vector3.forward, radius, .08f, .3f, 20, Grey, Solid.None);
            // The gems that blink before it turns back: either side of the way out onto the porch, and by its far end.
            float mid = F(R.LaneMid(lane)), wall = F(R.ChestZ1[lane][1]) - EndThick * .5f;
            foreach (int s in Sides)
            {
                string where = Names.Lane(lane) + Names.Side(s);
                Lamp(b.parent, "Cue scepter S" + where, V(mid + s * 1.3f, y + F(R.ChestRim) + .25f, wall), .4f, t => R.ScepterCueAt(lane, t));
                double along = R.ScepterLong(lane) - .1, across = s * 1.15;
                Vector3 foot = V(F(R.ScepterX(lane, along, across)), y, F(R.ScepterZ(lane, along, across)));
                YardKit.Cylinder(b.parent, "RW scepter lamp post", foot + Vector3.up * .3f, Vector3.up, .1f, .6f, Grey, Solid.None);
                Lamp(b.parent, "Cue scepter N" + where, foot + Vector3.up * .72f, .3f, t => R.ScepterCueAt(lane, t));
            }
        }

        // Over the earring chest's low rim at its inner north corner, and along the end wall there, a screen as high as the
        // other chests' rims: a leap from that corner over to the cushion left out the scepter.
        static void Screen(CourseBuilder b)
        {
            const int lane = R.LaneEast;
            int side = R.LaneSide(lane);
            string name = Names.Chest(lane, 1) + " screen";
            float mid = F(R.LaneMid(lane)), low = F(R.ChestY + R.RimLow), rim = F(R.ChestY + R.ChestRim), z1 = F(R.ChestZ1[lane][1]), outer = mid - side * F(R.ChestHalf),
                  inner = mid - side * F(R.ChestIn), door = mid - side * F(R.DoorHalf);
            void Stand(string part, float xa, float xb, float z0, float z2)
            {
                float x0 = Mathf.Min(xa, xb), x1 = Mathf.Max(xa, xb);
                Unseen(Block(b, name + part, x0, x1, low, rim, z0, z2));
                Balustrade(b, name + part, x0, x1, low, rim, z0, z2);
            }
            Stand(" side", outer, inner, F(R.ScreenZ0), z1);
            Stand(" end", inner, door, z1 - EndThick, z1);
        }
    }
}
