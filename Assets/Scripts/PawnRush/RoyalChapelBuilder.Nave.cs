using System.Collections.Generic;
using UnityEngine;
using RC = ChessFight.Network.RoyalChapelRules;
using Solid = ChessFight.PawnRush.YardKit.Solid;

namespace ChessFight.PawnRush
{
    // ③ The slope of votive candles and the nave's floor (R1186; v3 12-23: down across the nave to the north-west, in a frame
    // turned with it; v5 12-24: no drips and wicks over it any more, but a pinball table): the chute from the porch to the nave, one
    // pierced sheet whose wax runs (ChapelWaxFlow), between walls ChuteSide tall; in its sockets the glasses that throw whoever
    // touches them (ChapelVotives), two sockets open; at its foot the open floor before the organ, low walls round it, and the
    // pews beyond them (pictures).
    public static partial class RoyalChapelBuilder
    {
        static void Nave(CourseBuilder b, ChapelRound round)
        {
            float run = F(RC.ChuteRun), half = F(RC.ChuteHalf), top = F(RC.LoftY), bottom = F(RC.NaveY), side = F(RC.ChuteSide), wall = .3f;
            var c = Framed(b, Names.ChuteFrame, RC.ChuteFrame);
            Votives(b, round);
            // What the sockets are sunk in: a mass whose top lies under their feet.
            c.SlopeBetween("RC chute mass", V(0f, top, 0f), V(0f, bottom, run), half * 2f, 6f, -F(RC.SocketDeep) - .02f, b.kit.wallNoClimb, true);
            foreach (int s in new[] { -1, 1 })
                c.SlopeBetween("RC chute wall " + (s < 0 ? "W" : "E"), V(s * (half + wall * .5f), top, -.3f), V(s * (half + wall * .5f), bottom, run), wall, 6f, side, b.kit.wallNoClimb, true);
            // The floor before the organ: a low wall on either side of it, from the chute's foot to the organ's walk and to the
            // nave's north wall (never climbed, higher than a jump: a pawn does not leave the way). West of it the pit under the
            // trumpets.
            const float low = .95f;
            RC.ChuteFrame.To(-RC.ChuteHalf - .15, RC.ChuteRun, out double wx, out double wz);
            RC.ChuteFrame.To(RC.ChuteHalf + .15, RC.ChuteRun, out double ex, out double ez);
            LowWall(b, "RC forecourt wall W", new Vector2(F(wx), F(wz)), new Vector2(F(RC.PitX1), F(RC.LedgeSouth)), bottom, low);
            var bend = new Vector2(F(RC.CourtX1), F(RC.CourtZ));
            LowWall(b, "RC forecourt wall E", new Vector2(F(ex), F(ez)), bend, bottom, low);
            LowWall(b, "RC forecourt wall E north", bend, new Vector2(bend.x, F(RC.NaveZ1)), bottom, low);
            // The pews beyond, facing the altar: pictures on the nave's floor.
            float south = F(RC.NaveZ0);
            for (float z = south + 26.6f; z < south + 44.6f; z += 2.4f) Pew(b, F(RC.CourtX1) + 1.2f, F(RC.NaveX1) - 1.2f, z);
            for (float z = south + 4.6f; z < south + 14.6f; z += 2.4f) Pew(b, F(RC.GalleryX1) + .8f, south + .8f - z, z);   // to the chute's side wall
        }

        static void LowWall(CourseBuilder b, string name, Vector2 p, Vector2 q, float floor, float tall)
        {
            var way = q - p;
            var along = new CourseBuilder(b.kit, Root(b, name, V(p.x, 0f, p.y), Mathf.Atan2(way.x, way.y) * Mathf.Rad2Deg));
            Block(along, name, -.15f, .15f, floor, floor + tall, 0f, way.magnitude);
        }

        static void Pew(CourseBuilder b, float x0, float x1, float z)
        {
            if (x1 - x0 < 1.5f) return;
            float floor = F(RC.NaveY);
            Picture(b, "RC pew", V(x0, floor, z), V(x1, floor + .5f, z + .6f));
            Picture(b, "RC pew back", V(x0, floor, z - .15f), V(x1, floor + 1.0f, z));
        }

        // A builder in the chute's frame on its slope: x across it, z down along it from its mouth, y off the wax.
        static CourseBuilder Sloped(CourseBuilder b, string name)
        {
            var root = Root(b, name, V(F(RC.ChuteX), F(RC.LoftY), F(RC.ChuteZ)));
            root.localRotation = Quaternion.Euler(0f, F(RC.ChuteYaw), 0f) * Quaternion.Euler(F(RC.ChuteSlopeDegrees), 0f, 0f);
            return new CourseBuilder(b.kit, root);
        }

        // The wax and what stands in it: the pierced sheet, a gilded ring round every socket, and in each socket a glass on its dish -
        // or, where a round leaves it empty, a red ring down in its mouth. Every glass is built; the round's seed switches
        // (ChapelVotives). All of them look alike: nobody sees beforehand which could be missing.
        static void Votives(CourseBuilder b, ChapelRound round)
        {
            var c = Sloped(b, Names.Votives);
            var device = c.parent.gameObject.AddComponent<ChapelVotives>();
            float half = F(RC.ChuteHalf), run = F(RC.ChuteLong), r = F(RC.VotiveRadius), hole = F(RC.SocketRadius);
            var holes = new List<Vector2>();
            for (int i = 0; i < RC.VotiveCount; i++)
                if (RC.VotiveOpens(i)) holes.Add(new Vector2(F(RC.VotiveU[i]), F(RC.VotiveW[i])));
            var sheet = ChapelMesh.Pierced(Names.Chute, half, run, .5f, holes, hole, F(RC.SocketDeep));
            var chute = new GameObject(Names.Chute);
            chute.transform.SetParent(c.parent, false);
            chute.AddComponent<MeshFilter>().sharedMesh = sheet;
            chute.AddComponent<MeshRenderer>().sharedMaterials = new[] { b.kit.floorChecker, ChapelLook.Pit };
            chute.AddComponent<MeshCollider>().sharedMesh = sheet;
            Walkable(chute, true);
            chute.AddComponent<ChapelWaxFlow>().Configure(F(RC.WaxFlow), half, run);
            var rings = new ChapelMason(c.parent, "RC votive sockets");
            var glasses = new GameObject[RC.VotiveCount];
            var empties = new GameObject[RC.VotiveCount];
            var looks = new Transform[RC.VotiveCount];
            var flames = new Transform[RC.VotiveCount];
            for (int i = 0; i < RC.VotiveCount; i++)
            {
                var at = V(F(RC.VotiveU[i]), 0f, F(RC.VotiveW[i]));
                Hoop(rings, ChapelLook.Gold, at + Vector3.up * .02f, hole + .05f, .06f);
                var glass = Root(c, Names.Votive(i), at);
                glasses[i] = glass.gameObject;
                Unseen(YardKit.Cylinder(glass, Names.Votive(i) + " solid", V(0f, (F(RC.VotiveTall) - .4f) * .5f, 0f), Vector3.up, 2f * r, F(RC.VotiveTall) + .4f, Grey, Solid.NoClimb));
                looks[i] = VotiveGlass(glass, Names.Votive(i), r, F(RC.VotiveTall), hole, RC.VotiveRow[i] + i, out flames[i]);
                if (!RC.VotiveOpens(i)) continue;
                Unseen(YardKit.Cylinder(glass, Names.Votive(i) + " dish", V(0f, -.2f, 0f), Vector3.up, 2f * hole, .4f, Grey, Solid.NoClimb));
                var empty = Root(c, "Cue socket " + i, at);
                empties[i] = empty.gameObject;
                var red = new ChapelMason(empty, "Cue socket " + i);
                red.Lathe(ChapelLook.CueRed, V(0f, -.34f, 0f), Vector3.up, 32, new Vector2(hole - .10f, .30f), new Vector2(hole - .02f, .30f), new Vector2(hole - .02f, .30f), new Vector2(hole - .02f, 0f),
                          new Vector2(hole - .02f, 0f), new Vector2(hole - .10f, 0f), new Vector2(hole - .10f, 0f), new Vector2(hole - .10f, .30f));
                red.Raise();
            }
            rings.Raise();
            device.Configure(round, glasses, empties, looks, flames);
        }

        // A round bar lying level round `at`.
        static void Hoop(ChapelMason m, Material material, Vector3 at, float r, float bar, int sides = 28)
        {
            var line = new List<Vector3>();
            for (int k = 0; k < sides; k++)
            {
                float a = k * 2f * Mathf.PI / sides;
                line.Add(at + V(Mathf.Sin(a), 0f, Mathf.Cos(a)) * r);
            }
            m.Tube(material, line, bar, 6, true);
        }

        // A votive candle in its glass, standing on `parent`'s origin (its picture's root, which the device shakes about its foot):
        // coloured glass lit from within, gilded at its rim and foot, white wax, a wick and a flame of its own, on a gilded dish
        // `dish` wide either side.
        static Transform VotiveGlass(Transform parent, string name, float r, float tall, float dish, int colour, out Transform flame)
        {
            var look = new GameObject(name + " look").transform;
            look.SetParent(parent, false);
            var m = new ChapelMason(look, name);
            var glass = ChapelLook.Votive(colour, tall);
            m.Lathe(glass, Vector3.zero, Vector3.up, 28, new Vector2(r * .90f, 0f), new Vector2(r * .97f, tall * .3f), new Vector2(r * 1.01f, tall * .7f), new Vector2(r * 1.05f, tall));
            m.Lathe(ChapelLook.Gold, Vector3.zero, Vector3.up, 28, new Vector2(dish, .012f), new Vector2(dish - .05f, .035f), new Vector2(r * .95f, .02f), new Vector2(r * .85f, .06f));
            // The inside of its rim, down to the wax.
            m.Lathe(glass, V(0f, tall, 0f), Vector3.down, 28, new Vector2(r * .97f, 0f), new Vector2(r * .95f, .16f));
            m.Lathe(ChapelLook.Candle, V(0f, tall - .14f, 0f), Vector3.up, 28, new Vector2(r * .97f, 0f), new Vector2(r * .5f, .02f), new Vector2(0f, .05f));
            Hoop(m, ChapelLook.Gold, V(0f, tall, 0f), r * 1.02f, .055f);
            Hoop(m, ChapelLook.Gold, V(0f, tall * .22f, 0f), r * .965f, .03f);
            m.Rod(ChapelLook.Pit, V(0f, tall - .12f, 0f), V(.02f, tall + .12f, 0f), .03f, 6);
            m.Raise();
            flame = new GameObject(name + " flame").transform;
            flame.SetParent(look, false);
            flame.localPosition = V(0f, tall + .06f, 0f);
            var f = new ChapelMason(flame, name + " flame");
            f.Lathe(ChapelLook.Flame, Vector3.zero, Vector3.up, 14, new Vector2(0f, 0f), new Vector2(.12f, .10f), new Vector2(.155f, .22f), new Vector2(.12f, .38f), new Vector2(.05f, .56f), new Vector2(0f, .68f));
            f.Raise();
            return look;
        }
    }
}
