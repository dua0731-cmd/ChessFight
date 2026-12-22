using System.Collections.Generic;
using UnityEngine;
using RC = ChessFight.Network.RoyalChapelRules;
using Solid = ChessFight.PawnRush.YardKit.Solid;

namespace ChessFight.PawnRush
{
    // ③ The wax chute and the nave's floor (R1131; v3 12-23: down across the nave to the north-west, in a frame turned with
    // it): the chute from the porch to the nave (a sloped slab whose wax runs, ChapelWaxFlow) between walls ChuteSide tall, the
    // candle beams over it with their drips (ChapelWax), the two wicks; at its foot the open floor before the organ, low
    // walls round it, and the pews beyond them (pictures).
    public static partial class RoyalChapelBuilder
    {
        static void Nave(CourseBuilder b, ChapelRound round)
        {
            float run = F(RC.ChuteRun), half = F(RC.ChuteHalf), top = F(RC.LoftY), bottom = F(RC.NaveY), side = F(RC.ChuteSide), wall = .3f;
            var c = Framed(b, Names.ChuteFrame, RC.ChuteFrame);
            var chute = c.SlopeBetween(Names.Chute, V(0f, top, 0f), V(0f, bottom, run), half * 2f, 6f, 0f, b.kit.floorChecker, true);
            Walkable(chute, true);
            chute.AddComponent<ChapelWaxFlow>().Configure(F(RC.WaxFlow));
            foreach (int s in new[] { -1, 1 })
                c.SlopeBetween("RC chute wall " + (s < 0 ? "W" : "E"), V(s * (half + wall * .5f), top, -.3f), V(s * (half + wall * .5f), bottom, run), wall, 6f, side, b.kit.wallNoClimb, true);
            // The floor before the organ: a low wall on either side of it, from the chute's foot to the organ's towers (never
            // climbed, higher than a jump: a pawn does not leave the way).
            const float low = .95f;
            RC.ChuteFrame.To(-RC.ChuteHalf - .15, RC.ChuteRun, out double wx, out double wz);
            RC.ChuteFrame.To(RC.ChuteHalf + .15, RC.ChuteRun, out double ex, out double ez);
            RC.OrganFrame.To(-RC.PipeHalf - RC.TowerWide / 2, -RC.TowerOut, out double tx, out double tz);
            float north = F(RC.OrganZ + RC.PipeHalf + RC.TowerWide), face = F(RC.OrganX);
            LowWall(b, "RC forecourt wall S", new Vector2(F(wx), F(wz)), new Vector2(F(tx) - .3f, F(tz)), bottom, low);
            LowWall(b, "RC forecourt wall E", new Vector2(F(ex), F(ez)), new Vector2(F(ex), north), bottom, low);
            LowWall(b, "RC forecourt wall N", new Vector2(F(ex) + .15f, north - .15f), new Vector2(face, north - .15f), bottom, low);
            // The pews beyond, facing the altar: pictures on the nave's floor.
            for (float z = 72f; z < 90f; z += 2.4f) Pew(b, F(ex) + 1.2f, F(RC.NaveX1) - 1.2f, z);
            for (float z = 50f; z < 60f; z += 2.4f) Pew(b, F(RC.GalleryX1) + .8f, 40.5f - z, z);   // to the chute's side wall
            Wax(c, round);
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

        // The candle beams and their drips, the wicks and their flames, in the chute's frame: the beams over the upper chute hang
        // from the roof, those under the bridge of light from its lattice.
        static void Wax(CourseBuilder b, ChapelRound round)
        {
            var wax = Root(b, Names.Wax, Vector3.zero).gameObject.AddComponent<ChapelWax>();
            var drops = new Transform[RC.BeamCount];
            var dropLooks = new Renderer[RC.BeamCount];
            var rings = new Transform[RC.BeamCount];
            var ringLooks = new Renderer[RC.BeamCount];
            float r = F(RC.DripRadius);
            for (int beam = 0; beam < RC.BeamCount; beam++)
            {
                float z = F(RC.BeamOn[beam]), y = F(RC.BeamY(beam)), reach = F(RC.BeamReach), hung = RC.BeamUnderLight(beam) ? F(RC.GalleryY) - .2f : F(RC.ShellTop);
                Picture(b, "RC candle beam " + beam, V(-reach, y, z - .2f), V(reach, y + .35f, z + .2f));
                // The beam's chains up into the dark.
                foreach (int s in new[] { -1, 1 })
                    Picture(b, "RC candle beam chain " + beam, V(s * (reach - .4f) - .05f, y + .35f, z - .05f), V(s * (reach - .4f) + .05f, hung, z + .05f));
                for (int c = 0; c < RC.CandleCount; c++)
                {
                    float x = F(RC.CandleX[c]);
                    YardKit.Cylinder(b.parent, "RC candle " + beam + "-" + c, V(x, y - .35f, z), Vector3.up, .22f, .7f, Grey, Solid.None);
                }
                var drop = YardKit.Ball(wax.transform, "Cue drip " + beam, V(0f, y, z), .3f, RoyalVaultLook.CueRed, Solid.None);
                drops[beam] = drop.transform;
                dropLooks[beam] = drop.GetComponent<Renderer>();
                var ring = YardKit.Cylinder(wax.transform, "Cue drip ring " + beam, V(0f, F(RC.ChuteY(RC.BeamOn[beam])) + .03f, z), Vector3.up, 2f * r, .04f, RoyalVaultLook.CueRed, Solid.None);
                rings[beam] = ring.transform;
                ringLooks[beam] = ring.GetComponent<Renderer>();
            }
            wax.Configure(round, drops, dropLooks, rings, ringLooks);
            for (int w = 0; w < RC.WickCount; w++)
            {
                int wick = w;
                float x = F(RC.WickX[w]), z = F(RC.WickOn[w]), floor = F(RC.ChuteY(RC.WickOn[w]));
                YardKit.Cylinder(b.parent, "RC wick plate " + w, V(x, floor + .03f, z), Vector3.up, 2f * F(RC.WickRadius), .06f, Grey, Solid.None);
                YardKit.Cylinder(b.parent, "RC wick " + w, V(x, floor + .35f, z), Vector3.up, .16f, .6f, Grey, Solid.None);
                ClockLamp(b.parent, "Cue wick " + w, V(x, floor + .85f, z), .4f, t => RC.WickCue(t, round.Seed, wick));
            }
        }
    }
}
