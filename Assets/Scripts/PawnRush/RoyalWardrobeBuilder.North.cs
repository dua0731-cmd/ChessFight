using UnityEngine;
using R = ChessFight.Network.RoyalWardrobeRules;
using Solid = ChessFight.PawnRush.YardKit.Solid;

namespace ChessFight.PawnRush
{
    // Act 3 of the royal wardrobe (R969, design v0.2 7 the wardrobe terraces and the King's Door; R1028: beat 6, right
    // north of the music box): the north landing (CP6) the music box's north gate opens onto, the stair from it up into
    // the lowest gallery's pocket, the wardrobe terraces and the mirror dais at the hall's north end.
    //
    // The terraces are five storeys of wardrobes, each storey's roof the next gallery. A storey is a block the height of
    // its gallery in front (its top is the wardrobes' floor), three piers and two back walls up to the roof, and the roof
    // itself - the gallery above - in pieces round the two roof doors. A wardrobe is open to the gallery in front and
    // WardrobeIn deep; on its back wall hangs the ladder, the terraces' one thing to climb ("Climb ladder k-s"), whose top
    // is level with the gallery above, so whoever climbs it comes up onto the back of that gallery. Its roof door is a
    // board hinged on its outer edge (a kinematic body), its hat-box pile a block at rest behind the back wall, inside the
    // terraces' own mass; WardrobeDoors judges who is on a ladder and moves both (which wardrobe of a storey is true is the
    // round's seed's). A lamp over each doorway is lit once its wardrobe is proven true.
    //
    // A rolling garment rack runs the front strip of each gallery (a WardrobeMover with a hit shell). The top tier carries
    // on north as the mirror dais (CP9), and the King's Door stands open in the hall's north wall behind it.
    public static partial class RoyalWardrobeBuilder
    {
        public static partial class Names
        {
            public const string Doors = "RW wardrobe doors", LidBody = "RW roof door board", PileBody = "RW hat-box pile body", RackBody = "RW garment rack body";
            // Storey k's wardrobe on a side: its root (the doorway's floor middle, +z into the wardrobe), its ladder, its roof
            // door's root (on the hinge) and its pile's root (on the back wall's foot).
            public static string Wardrobe(int storey, int side) => "RW wardrobe " + (storey + 1) + Side(side);
            public static string Ladder(int storey, int side) => "Climb ladder " + (storey + 1) + Side(side);
            public static string Lid(int storey, int side) => "RW roof door " + (storey + 1) + Side(side);
            public static string Pile(int storey, int side) => "RW hat-box pile " + (storey + 1) + Side(side);
            // Gallery g's rolling rack: its WardrobeMover root.
            public static string Rack(int gallery) => "RW garment rack " + gallery;
        }

        const float LidGap = .04f, LampDiameter = .4f, JudgeUnderRoof = .05f, PileBack = .15f;

        static void North(CourseBuilder b, WardrobeRound round)
        {
            float half = F(R.TerraceHalf), foot = F(R.TerraceY0) - SlabDeep;
            Landing(b);
            // The lowest gallery stands on its own block.
            FloorNC(b, Names.Gallery(0), -half, half, foot, F(R.GalleryY(0)), F(R.GalleryZ0(0)), F(R.GalleryZ1(0)));

            int count = R.Storeys * 2;
            var doors = Root(b, Names.Doors, Vector3.zero).gameObject.AddComponent<WardrobeDoors>();
            BoxCollider[] judges = new BoxCollider[count], rooms = new BoxCollider[count];
            Rigidbody[] lids = new Rigidbody[count], piles = new Rigidbody[count];
            for (int k = 0; k < R.Storeys; k++)
            {
                Storey(b, k);
                foreach (int side in new[] { R.SideWest, R.SideEast })
                    Wardrobe(b, doors, k, side, judges, rooms, lids, piles);
                Rack(b, k);
            }
            doors.Configure(judges, rooms, lids, piles);
            Dais(b);
        }

        // ------------------------------------------------------------------ the north landing and the stair

        // The landing north of the music box, and the stair along its north edge: StairSteps slabs side by side, each a
        // jump higher than the one before, the last one a jump under the lowest gallery - whoever comes up it stands in the
        // pocket that gallery's rack leaves. Railed on the two sides that look out over the well (north, and the lowest
        // step's west end): a pawn that jumps up a step does not jump off it. The landing's own north edge is railed west
        // of the stair (the lowest step's front is the one way on), and east of it the slot between the landing and the
        // lowest gallery's underside is walled.
        static void Landing(CourseBuilder b)
        {
            float ground = F(R.Ground), rail = F(R.RailThick), z0 = F(R.StairZ0), z1 = F(R.StairZ1), north = F(R.NorthZ1);
            Slab(b, Names.NorthLanding, F(R.NorthX0), F(R.NorthX1), F(R.NorthZ0), north, ground);
            for (int step = 0; step < R.StairSteps; step++)
            {
                float x0 = F(R.StairX0(step)), x1 = F(R.StairX1(step)), top = F(R.StairTop(step));
                Slab(b, Names.Stair(step), x0, x1, z0, z1, top);
                Rail(b, "RW rail stair N " + (step + 1), x0, x1, z1, z1 + rail, top);
                if (step == 0) Rail(b, "RW rail stair W", x0 - rail, x0, z0, z1 + rail, top);
            }
            Rail(b, "RW rail north landing N", F(R.NorthX0), F(R.StairX0(0)) - rail, north, north + rail, ground);
            Block(b, "RW gallery 0 foot", -F(R.TerraceHalf), F(R.NorthX1), ground - SlabDeep, F(R.TerraceY0) - SlabDeep, z0, z0 + rail);
        }

        // ------------------------------------------------------------------ a storey and its two wardrobes

        // Storey k's own mass: its base, its piers, and its roof - gallery k + 1 - but for the two roof doors.
        static void Storey(CourseBuilder b, int k)
        {
            float half = F(R.TerraceHalf), foot = F(R.TerraceY0) - SlabDeep, y0 = F(R.GalleryY(k)), y1 = F(R.GalleryY(k + 1)), ceiling = y1 - F(R.RoofThick);
            float zf = F(R.StoreyFrontZ(k)), zb = zf + F(R.TerraceDeep), back = zf + F(R.WardrobeIn), hatch = back - F(R.HatchDeep);
            float inner = F(R.DoorX - R.WardrobeWide / 2), outer = F(R.DoorX + R.WardrobeWide / 2);
            float l0 = F(R.DoorX - R.LadderWide / 2), l1 = F(R.DoorX + R.LadderWide / 2);
            string storey = "RW storey " + (k + 1), gallery = Names.Gallery(k + 1);
            // Its top is the wardrobes' floor, level with the gallery in front.
            FloorNC(b, storey + " base", -half, half, foot, y0, zf, zb);
            Block(b, storey + " pier", -inner, inner, y0, ceiling, zf, zb);
            Block(b, storey + " pier W", -half, -outer, y0, ceiling, zf, zb);
            Block(b, storey + " pier E", outer, half, y0, ceiling, zf, zb);
            // The roof: the front strip (the rack's), the strip behind the roof doors (where the ladders come up), and the
            // band between them round the two doors.
            FloorNC(b, gallery, -half, half, ceiling, y1, zf, hatch);
            FloorNC(b, gallery + " back", -half, half, ceiling, y1, back, zb);
            FloorNC(b, gallery + " band W", -half, -l1, ceiling, y1, hatch, back);
            FloorNC(b, gallery + " band", -l0, l0, ceiling, y1, hatch, back);
            FloorNC(b, gallery + " band E", l1, half, ceiling, y1, hatch, back);
        }

        static void Wardrobe(CourseBuilder b, WardrobeDoors doors, int storey, int side, BoxCollider[] judges, BoxCollider[] rooms, Rigidbody[] lids, Rigidbody[] piles)
        {
            int k = storey, sd = side, index = WardrobeDoors.Index(storey, side);   // copied: the lamp's lambda keeps its own
            float y0 = F(R.GalleryY(k)), y1 = F(R.GalleryY(k + 1)), tall = y1 - y0, roof = F(R.RoofThick), clear = tall - roof;
            float zf = F(R.StoreyFrontZ(k)), deep = F(R.WardrobeIn), back = zf + deep, zb = zf + F(R.TerraceDeep);
            float wide = F(R.WardrobeWide), ladder = F(R.LadderWide), rung = F(R.LadderThick), hatch = F(R.HatchDeep), mid = side * F(R.DoorX);
            float x0 = Mathf.Min(F(R.WardrobeX0(side)), F(R.WardrobeX1(side))), x1 = Mathf.Max(F(R.WardrobeX0(side)), F(R.WardrobeX1(side)));
            string name = Names.Wardrobe(k, side);

            // The wall behind the ladder.
            Block(b, name + " back", x0, x1, y0, y1 - roof, back, zb);

            // The wardrobe's own frame: the doorway's floor middle, +z into it.
            var root = Root(b, name, V(mid, y0, zf));
            // The ladder: its top level with the gallery above (it stands in the roof door's opening).
            YardKit.Box(root, Names.Ladder(k, side), V(0f, tall * .5f, deep - rung * .5f), V(ladder, tall, rung), Grey, Solid.Solid);
            // The band of the ladder over JudgeAt, and the wardrobe's inside: boxes WardrobeDoors looks in.
            // (The judge's band ends under the roof: a pawn walking on the gallery above is not on this ladder.)
            judges[index] = Zone(root, name + " judge", V(0f, (F(R.JudgeAt) + clear - JudgeUnderRoof) * .5f, deep - .55f),
                                 V(ladder + .3f, clear - JudgeUnderRoof - F(R.JudgeAt), 1.1f));
            rooms[index] = Zone(root, name + " room", V(0f, clear * .5f, deep * .5f), V(wide - .1f, clear, deep));
            // Lit once this wardrobe is proven true.
            Lamp(root, "Cue wardrobe " + (k + 1) + Names.Side(sd), V(0f, clear - LampDiameter * .6f, -LampDiameter * .45f), LampDiameter,
                 t => doors.Proven(k, sd) ? R.Cue.Go : R.Cue.Off);
            // Robes hanging across the doorway hide what is inside (pictures: pawns walk through them).
            for (int i = 0; i < 5; i++)
                Part(root, "RW hanging robe", V(-wide * .5f + wide * (i + .5f) / 5f, clear - .85f, .4f + .18f * (i % 2)), V(wide / 5f - .12f, 1.5f, .08f), Solid.None);

            // The roof door: a board in the gallery above, hinged on its outer edge (the root's z axis).
            var lid = Root(b, Names.Lid(k, side), V(side * F(R.DoorX + R.LadderWide / 2), y1, back - rung - (hatch - rung) * .5f));
            lids[index] = Kinematic(lid);
            Walkable(Part(lid, Names.LidBody, V(-side * ladder * .5f, -roof * .5f, 0f), V(ladder - LidGap, roof, hatch - rung - LidGap), Solid.NoClimb));

            // The hat-box pile: at rest behind the back wall (inside the terraces' mass, PileBack clear of the wall's face);
            // spilled, it comes forward and fills the wardrobe to its doorway.
            var pile = Root(b, Names.Pile(k, side), V(mid, y0, back));
            piles[index] = Kinematic(pile);
            Part(pile, Names.PileBody, V(0f, clear * .5f - .02f, deep * .5f + PileBack), V(wide - .16f, clear - .1f, deep), Solid.NoClimb);
            // Hat boxes in relief on its face (pictures).
            for (int i = 0; i < 6; i++)
                Part(pile, "RW hat box", V(-wide * .36f + wide * .145f * i, .35f + .62f * (i % 3), PileBack - .05f), V(.55f, .5f, .1f), Solid.None);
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

        // ------------------------------------------------------------------ the racks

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

        // ------------------------------------------------------------------ the mirror dais and the King's Door

        static void Dais(CourseBuilder b)
        {
            float half = F(R.TerraceHalf), foot = F(R.TerraceY0) - SlabDeep, top = F(R.ExitY), dais = F(R.DaisHalf), door = F(R.DoorWide / 2), doorTall = F(R.DoorTall);
            float dz0 = F(R.GalleryZ1(R.Storeys)), dz1 = F(R.DaisZ1);
            FloorNC(b, Names.Dais, -dais, dais, foot, top, dz0, dz1);
            // Walled where the tier is wider than the dais.
            Block(b, "RW dais wall W", -half, -dais, foot, top + 6f, dz0, dz1);
            Block(b, "RW dais wall E", dais, half, foot, top + 6f, dz0, dz1);
            // The three-leaf mirror on the west wall and the King's mannequin in the finished robe (pictures).
            for (int leaf = 0; leaf < 3; leaf++)
                Picture(b, "RW mirror leaf " + (leaf + 1), V(-dais, top + .4f, dz0 + 1f + leaf * 2.3f), V(-dais + .12f, top + 4.4f, dz0 + 2.9f + leaf * 2.3f));
            Figure(b.parent, "RW King's mannequin", V(dais - 2.1f, top, dz0 + 4.4f));
            // The King's Door: its frame, a crown over it, and its two leaves thrown open into the hall (pictures).
            Picture(b, "RW King's Door frame W", V(-door - .5f, top, dz1 - .4f), V(-door, top + doorTall, dz1));
            Picture(b, "RW King's Door frame E", V(door, top, dz1 - .4f), V(door + .5f, top + doorTall, dz1));
            Picture(b, "RW King's Door frame top", V(-door - .5f, top + doorTall, dz1 - .4f), V(door + .5f, top + doorTall + .5f, dz1));
            Picture(b, "RW King's Door crown band", V(-1.6f, top + doorTall + .5f, dz1 - .35f), V(1.6f, top + doorTall + .9f, dz1 - .05f));
            for (int i = 0; i < 5; i++)
                Picture(b, "RW King's Door crown point", V(-1.5f + .7f * i, top + doorTall + .9f, dz1 - .3f), V(-1.3f + .7f * i, top + doorTall + (i % 2 == 0 ? 1.7f : 1.35f), dz1 - .1f));
            foreach (int side in new[] { R.SideWest, R.SideEast })
            {
                // A leaf half the door wide, swung back against the dais' side.
                var leaf = Root(b, "RW King's Door leaf " + Names.Side(side), V(side * door, top, dz1 - .2f), -side * 100f);
                Part(leaf, "RW King's Door leaf board", V(-side * door * .5f, doorTall * .5f, 0f), V(door, doorTall, .25f), Solid.None);
            }
        }
    }
}
