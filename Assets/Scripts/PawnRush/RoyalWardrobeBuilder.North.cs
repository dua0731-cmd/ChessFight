using UnityEngine;
using R = ChessFight.Network.RoyalWardrobeRules;
using Solid = ChessFight.PawnRush.YardKit.Solid;

namespace ChessFight.PawnRush
{
    // The royal wardrobe's south end (R969; R1055: course 1, the first thing past the doorway - the user, 12-10: "'옷장
    // 속으로' 코스를 왕실 옷방 맵의 첫 번째 코스로"): the doorway (CP0), and the wardrobe terraces up to the top gallery, the
    // fork (CP1), where the two lanes of chests start.
    //
    // The terraces are three storeys of wardrobes (RoyalWardrobeRules.WardrobeCount: four, three, two), each storey's roof the
    // next gallery. A storey is a block the height of its gallery in front (its top is the wardrobes' floor), the piers
    // between its wardrobes and their back walls up to the roof, and the roof itself - the gallery above - in pieces round the
    // roof doors. A wardrobe is open to the gallery in front and WardrobeIn deep; on its back wall hangs the ladder, the
    // terraces' one thing to climb ("Climb ladder k-s"), whose top is level with the gallery above, so whoever climbs it
    // comes up onto the back of that gallery. Its roof door is a board hinged on one edge (a kinematic body), its hat-box pile
    // a block at rest behind the back wall, inside the terraces' own mass; WardrobeDoors judges who is on a ladder and moves
    // both, and puts both back. A lamp over each doorway shows what it does now.
    //
    // A rolling garment rack runs the front strip of each gallery under a storey (a WardrobeMover with a hit shell). The top
    // gallery is railed along its north edge but where the boards onto the two lanes' first chests start.
    public static partial class RoyalWardrobeBuilder
    {
        public static partial class Names
        {
            public const string Doors = "RW wardrobe doors", LidBody = "RW roof door board", PileBody = "RW hat-box pile body", RackBody = "RW garment rack body";
            // Wardrobe `slot` (0 the westmost) of storey k: its root (the doorway's floor middle, +z into the wardrobe), its
            // ladder, its roof door's root (on the hinge) and its pile's root (on the back wall's foot).
            public static string Wardrobe(int storey, int slot) => "RW wardrobe " + (storey + 1) + "-" + (slot + 1);
            public static string Ladder(int storey, int slot) => "Climb ladder " + (storey + 1) + "-" + (slot + 1);
            public static string Lid(int storey, int slot) => "RW roof door " + (storey + 1) + "-" + (slot + 1);
            public static string Pile(int storey, int slot) => "RW hat-box pile " + (storey + 1) + "-" + (slot + 1);
            // Gallery g's rolling rack: its WardrobeMover root.
            public static string Rack(int gallery) => "RW garment rack " + gallery;
        }

        const float LidGap = .04f, LampDiameter = .4f, JudgeUnderRoof = .05f, PileBack = .15f, HatchOver = 1.1f;
        // How wide a doorway robe is once it is gathered to the side.
        const float RobeGathered = .22f;

        static void North(CourseBuilder b)
        {
            float half = F(R.TerraceHalf), foot = F(R.TerraceY0) - SlabDeep;
            // The doorway: the hall's floor from the threshold to the lowest gallery.
            Slab(b, Names.Doorway, -half, half, 0f, F(R.DoorwayZ1), F(R.Ground));
            // The lowest gallery stands on its own block.
            FloorNC(b, Names.Gallery(0), -half, half, foot, F(R.GalleryY(0)), F(R.GalleryZ0(0)), F(R.GalleryZ1(0)));

            int count = R.WardrobeTotal;
            var doors = Root(b, Names.Doors, Vector3.zero).gameObject.AddComponent<WardrobeDoors>();
            BoxCollider[] judges = new BoxCollider[count], rooms = new BoxCollider[count], hatches = new BoxCollider[count];
            Rigidbody[] lids = new Rigidbody[count], piles = new Rigidbody[count];
            int[] hinges = new int[count];
            for (int k = 0; k < R.Storeys; k++)
            {
                Storey(b, k);
                for (int slot = 0; slot < R.WardrobeCount[k]; slot++)
                    Wardrobe(b, doors, k, slot, judges, rooms, hatches, lids, hinges, piles);
                Rack(b, k);
            }
            doors.Configure(judges, rooms, hatches, lids, hinges, piles);
            TopRails(b);
        }

        // ------------------------------------------------------------------ a storey and its wardrobes

        // Storey k's own mass: its base, the piers between its wardrobes, and its roof - gallery k + 1 - but for the roof doors.
        static void Storey(CourseBuilder b, int k)
        {
            float half = F(R.TerraceHalf), foot = F(R.TerraceY0) - SlabDeep, y0 = F(R.GalleryY(k)), y1 = F(R.GalleryY(k + 1)), ceiling = y1 - F(R.RoofThick);
            float zf = F(R.StoreyFrontZ(k)), zb = zf + F(R.TerraceDeep), back = zf + F(R.WardrobeIn), hatch = back - F(R.HatchDeep), ladder = F(R.LadderWide) * .5f;
            string storey = "RW storey " + (k + 1), gallery = Names.Gallery(k + 1);
            int n = R.WardrobeCount[k];
            // Its top is the wardrobes' floor, level with the gallery in front.
            FloorNC(b, storey + " base", -half, half, foot, y0, zf, zb);
            // The piers, from the hall's west wall to the first wardrobe, between each two, and from the last to the east wall.
            float from = -half;
            for (int s = 0; s <= n; s++)
            {
                float to = s < n ? F(R.WardrobeX0(k, s)) : half;
                if (to - from > .01f) Block(b, storey + " pier " + s, from, to, y0, ceiling, zf, zb);
                if (s < n) from = F(R.WardrobeX1(k, s));
            }
            // The roof: the front strip (the rack's), the strip behind the roof doors (where the ladders come up), and the
            // band between them round the roof doors.
            FloorNC(b, gallery, -half, half, ceiling, y1, zf, hatch);
            FloorNC(b, gallery + " back", -half, half, ceiling, y1, back, zb);
            from = -half;
            for (int s = 0; s <= n; s++)
            {
                float to = s < n ? F(R.WardrobeX[k][s]) - ladder : half;
                if (to - from > .01f) FloorNC(b, gallery + " band " + s, from, to, ceiling, y1, hatch, back);
                if (s < n) from = F(R.WardrobeX[k][s]) + ladder;
            }
        }

        static void Wardrobe(CourseBuilder b, WardrobeDoors doors, int storey, int slot, BoxCollider[] judges, BoxCollider[] rooms, BoxCollider[] hatches,
                             Rigidbody[] lids, int[] hinges, Rigidbody[] piles)
        {
            int k = storey, index = R.WardrobeIndex(storey, slot);   // copied: the lamp's lambda keeps its own
            float y0 = F(R.GalleryY(k)), y1 = F(R.GalleryY(k + 1)), tall = y1 - y0, roof = F(R.RoofThick), clear = tall - roof;
            float zf = F(R.StoreyFrontZ(k)), deep = F(R.WardrobeIn), back = zf + deep, zb = zf + F(R.TerraceDeep);
            float wide = F(R.WardrobeWide), ladder = F(R.LadderWide), rung = F(R.LadderThick), hatch = F(R.HatchDeep), mid = F(R.WardrobeX[k][slot]);
            float x0 = F(R.WardrobeX0(k, slot)), x1 = F(R.WardrobeX1(k, slot));
            // The roof door is hinged on the edge away from the middle line (east on the middle one): it swings up toward it.
            int hinge = mid < -.01f ? R.SideWest : R.SideEast;
            string name = Names.Wardrobe(k, slot);

            // The wall behind the ladder.
            Block(b, name + " back", x0, x1, y0, y1 - roof, back, zb);

            // The wardrobe's own frame: the doorway's floor middle, +z into it.
            var root = Root(b, name, V(mid, y0, zf));
            // The ladder: its top level with the gallery above (it stands in the roof door's opening).
            YardKit.Box(root, Names.Ladder(k, slot), V(0f, tall * .5f, deep - rung * .5f), V(ladder, tall, rung), Grey, Solid.Solid);
            // The band of the ladder over JudgeAt, the wardrobe's inside, and the roof door's opening with the air over it:
            // boxes WardrobeDoors looks in. (The judge's band ends under the roof: a pawn walking on the gallery above is not on
            // this ladder.)
            judges[index] = Zone(root, name + " judge", V(0f, (F(R.JudgeAt) + clear - JudgeUnderRoof) * .5f, deep - .55f),
                                 V(ladder + .3f, clear - JudgeUnderRoof - F(R.JudgeAt), 1.1f));
            rooms[index] = Zone(root, name + " room", V(0f, clear * .5f, deep * .5f), V(wide - .1f, clear, deep));
            hatches[index] = Zone(root, name + " hatch", V(0f, clear + (roof + HatchOver) * .5f, deep - rung - (hatch - rung) * .5f),
                                  V(ladder, roof + HatchOver, hatch - rung));
            // What it does now: green while it stands open, red while it spills.
            Lamp(root, "Cue wardrobe " + (k + 1) + "-" + (slot + 1), V(0f, clear - LampDiameter * .6f, -LampDiameter * .45f), LampDiameter, t => doors.Lamp(index));
            // Robes hanging in the doorway (pictures: pawns walk through them). Five hung across it and hid the ladder until
            // R1126; now the outer two hang as they did, the two next to them are gathered beside those, and the middle one
            // is thrown up over the bar: the ladder shows from the gallery before a pawn has walked in.
            float fifth = wide / 5f;
            for (int i = 0; i < 5; i++)
            {
                float x = -wide * .5f + fifth * (i + .5f), z = .4f + .18f * (i % 2);
                if (i == 0 || i == 4) Part(root, "RW hanging robe", V(x, clear - .85f, z), V(fifth - .12f, 1.5f, .08f), Solid.None);
                else if (i == 2) Part(root, "RW hanging robe", V(x, clear - .3f, z), V(fifth * 3f - .12f, .4f, .08f), Solid.None);
                else Part(root, "RW hanging robe", V(x + (i - 2) * (fifth * .5f - .06f - RobeGathered * .5f), clear - .85f, z), V(RobeGathered, 1.5f, .14f), Solid.None);
            }

            // The roof door: a board in the gallery above, hinged on one edge (the root's z axis).
            var lid = Root(b, Names.Lid(k, slot), V(mid + hinge * ladder * .5f, y1, back - rung - (hatch - rung) * .5f));
            lids[index] = Kinematic(lid);
            hinges[index] = hinge;
            Walkable(Part(lid, Names.LidBody, V(-hinge * ladder * .5f, -roof * .5f, 0f), V(ladder - LidGap, roof, hatch - rung - LidGap), Solid.NoClimb));

            // The hat-box pile: at rest behind the back wall (inside the terraces' mass, PileBack clear of the wall's face);
            // spilled, it comes forward and fills the wardrobe to its doorway, and goes back.
            var pile = Root(b, Names.Pile(k, slot), V(mid, y0, back));
            piles[index] = Kinematic(pile);
            Part(pile, Names.PileBody, V(0f, clear * .5f - .02f, deep * .5f + PileBack), V(wide - .16f, clear - .1f, deep), Solid.NoClimb);
            // Hat boxes in relief on its face (pictures).
            for (int i = 0; i < 6; i++)
                Part(pile, "RW hat box", V(-wide * .36f + wide * .145f * i, .35f + .62f * (i % 3), PileBack - .05f), V(.55f, .5f, .1f), Solid.None);
            // Behind the top storey there is no next storey's mass to hold the pile at rest: a housing does, its top level
            // with the gallery.
            float pileEnd = back + PileBack + deep + .1f;
            if (pileEnd > zb && k == R.Storeys - 1) FloorNC(b, name + " pile housing", x0, x1, y0 - roof, y1, zb, pileEnd);
        }

        // A box a part looks for pawns in: a trigger, read for its place and size.
        static BoxCollider Zone(Transform parent, string name, Vector3 center, Vector3 size)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = center;
            var box = go.AddComponent<BoxCollider>();
            box.isTrigger = true;
            box.size = size;
            return box;
        }

        // A body moved by its part, not by the clock: kinematic, swept as it moves.
        static Rigidbody Kinematic(Transform root)
        {
            var body = root.gameObject.AddComponent<Rigidbody>();
            body.isKinematic = true;
            body.useGravity = false;
            body.interpolation = RigidbodyInterpolation.Interpolate;
            body.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
            return body;
        }

        // ------------------------------------------------------------------ the racks and the top gallery's rail

        // Gallery g's rolling garment rack: it runs the gallery's front strip from end to end and strikes along its way.
        static void Rack(CourseBuilder b, int gallery)
        {
            int g = gallery;   // copied: the lambda keeps its own
            float longX = F(R.RackLong), tall = F(R.RackTall), deep = F(R.RackStrip) - .2f;
            var rack = Root(b, Names.Rack(g), V(0f, F(R.GalleryY(g)), F(R.GalleryZ0(g)) + F(R.RackStrip) * .5f));
            rack.gameObject.AddComponent<WardrobeMover>().Configure(t => V(F(R.RackX(g, t)), 0f, 0f));
            SeeThrough(Part(rack, Names.RackBody, V(0f, tall * .5f + .04f, 0f), V(longX, tall, deep), Solid.NoClimb));
            Part(rack, "RW rack rail", V(0f, tall + .25f, 0f), V(longX + .3f, .1f, .1f), Solid.None);
            // Who pushes it (a picture).
            Figure(rack, "RW rack maid", V(-longX * .5f - .45f, 0f, 0f));
            var impact = YardKit.Shell(rack, Names.Hit(Names.Rack(g)), V(0f, tall * .5f, 0f), V(longX + .3f, tall, deep + .2f), F(R.RackHit));
            impact.knockdownSpeed = 3f;
            impact.minSpeed = 1f;
            impact.knockdownSeconds = .6f;
            impact.speedScale = 0f;
            impact.maxPush = F(R.RackHit);
            impact.lift = F(R.RackLift);
            impact.alongShare = 1f;
            impact.replaceSpeed = true;
            impact.cooldown = .6f;
        }

        // The top gallery's north edge: railed but where the two lanes of chests start.
        static void TopRails(CourseBuilder b)
        {
            float half = F(R.TerraceHalf), top = F(R.TopY), z1 = F(R.TopZ1), rail = F(R.RailThick), inner = F(R.LaneX - R.ChestIn), outer = F(R.LaneX + R.ChestIn);
            Rail(b, "RW rail top gallery W", -half, -outer, z1 - rail, z1, top);
            Rail(b, "RW rail top gallery", -inner, inner, z1 - rail, z1, top);
            Rail(b, "RW rail top gallery E", outer, half, z1 - rail, z1, top);
        }
    }
}
