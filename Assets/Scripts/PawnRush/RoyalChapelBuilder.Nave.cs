using System.Collections.Generic;
using UnityEngine;
using RC = ChessFight.Network.RoyalChapelRules;
using Solid = ChessFight.PawnRush.YardKit.Solid;

namespace ChessFight.PawnRush
{
    // ② The wax chute and the nave, ③ the organ (R1131): the chute from the porch down to the nave (a sloped slab whose wax
    // runs, ChapelWaxFlow) between walls ChuteSide tall, the candle beams over it with their drips (ChapelWax), the two
    // wicks, the nave's pews either side of the way; then the organ: its case from the choir floor to the loft's deck, its
    // face at OrganZ never climbed, the screens either side closing the nave, the pipe towers flanking the deck, and the
    // three bellows pedals before it (ChapelPedal) with their lamps and charge bars on the case's face.
    public static partial class RoyalChapelBuilder
    {
        static void Nave(CourseBuilder b, ChapelRound round)
        {
            float z0 = F(RC.ChuteZ0), z1 = F(RC.ChuteZ1), half = F(RC.ChuteHalf), top = F(RC.Ground), bottom = F(RC.NaveY), side = F(RC.ChuteSide), wall = .3f;
            var chute = b.SlopeBetween(Names.Chute, V(0f, top, z0), V(0f, bottom, z1), half * 2f, 9f, 0f, b.kit.floorChecker, true);
            Walkable(chute, true);
            chute.AddComponent<ChapelWaxFlow>().Configure(F(RC.WaxFlow));
            foreach (int s in new[] { -1, 1 })
                b.SlopeBetween("RC chute wall " + (s < 0 ? "W" : "E"), V(s * (half + wall * .5f), top, z0 - .3f), V(s * (half + wall * .5f), bottom, z1), wall, 9f, side, b.kit.wallNoClimb, true);
            // The basin's and the forecourt's sides: low walls in front of the pews (never climbed: a pawn does not leave the way).
            float basin = F(RC.BasinHalf), fore = F(RC.ForecourtHalf), f0 = F(RC.ForecourtZ0), organ = F(RC.OrganZ), pew = .9f;
            foreach (int s in new[] { -1, 1 })
            {
                string n = s < 0 ? "W" : "E";
                Block(b, "RC basin wall " + n, s < 0 ? -basin - wall : basin, s < 0 ? -basin : basin + wall, bottom, bottom + pew, z1, f0);
                // Where the chute's wall ends and the basin's begins.
                Block(b, "RC basin corner " + n, s < 0 ? -basin - wall : half, s < 0 ? -half : basin + wall, bottom, bottom + side, z1 - wall, z1);
                Block(b, "RC forecourt step " + n, s < 0 ? -fore - wall : basin, s < 0 ? -basin : fore + wall, bottom, bottom + pew, f0 - wall, f0);
                Block(b, "RC forecourt wall " + n, s < 0 ? -fore - wall : fore, s < 0 ? -fore : fore + wall, bottom, bottom + pew, f0, organ);
                // The pews beyond, pictures on the nave's floor.
                for (float z = z0 + 2f; z < organ - 3f; z += 2.4f)
                {
                    float inner = z < f0 ? basin + 1.2f : fore + 1.2f;
                    if (z < z1) inner = half + 2.2f;
                    Picture(b, "RC pew " + n, V(s < 0 ? -15.5f : inner, bottom, z), V(s < 0 ? -inner : 15.5f, bottom + .5f, z + .6f));
                    Picture(b, "RC pew back " + n, V(s < 0 ? -15.5f : inner, bottom, z + .6f), V(s < 0 ? -inner : 15.5f, bottom + 1.0f, z + .75f));
                }
            }
            Wax(b, round);
        }

        // The candle beams and their drips, the wicks and their flames.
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
                float z = F(RC.BeamZ[beam]), y = F(RC.BeamY(beam)), reach = F(RC.CandleX[RC.CandleCount - 1]) + 1.5f;
                Picture(b, "RC candle beam " + beam, V(-reach, y, z - .2f), V(reach, y + .35f, z + .2f));
                // The beam's chains up into the dark.
                foreach (int s in new[] { -1, 1 })
                    Picture(b, "RC candle beam chain " + beam, V(s * reach - .05f, y + .35f, z - .05f), V(s * reach + .05f, F(RC.ShellTop), z + .05f));
                for (int c = 0; c < RC.CandleCount; c++)
                {
                    float x = F(RC.CandleX[c]);
                    YardKit.Cylinder(b.parent, "RC candle " + beam + "-" + c, V(x, y - .35f, z), Vector3.up, .22f, .7f, Grey, Solid.None);
                }
                var drop = YardKit.Ball(wax.transform, "Cue drip " + beam, V(0f, y, z), .3f, RoyalVaultLook.CueRed, Solid.None);
                drops[beam] = drop.transform;
                dropLooks[beam] = drop.GetComponent<Renderer>();
                var ring = YardKit.Cylinder(wax.transform, "Cue drip ring " + beam, V(0f, F(RC.ChuteY(RC.BeamZ[beam])) + .03f, z), Vector3.up, 2f * r, .04f, RoyalVaultLook.CueRed, Solid.None);
                rings[beam] = ring.transform;
                ringLooks[beam] = ring.GetComponent<Renderer>();
            }
            wax.Configure(round, drops, dropLooks, rings, ringLooks);
            for (int w = 0; w < RC.WickCount; w++)
            {
                int wick = w;
                float x = F(RC.WickX[w]), z = F(RC.WickZ[w]), floor = F(RC.ChuteY(RC.WickZ[w]));
                YardKit.Cylinder(b.parent, "RC wick plate " + w, V(x, floor + .03f, z), Vector3.up, 2f * F(RC.WickRadius), .06f, Grey, Solid.None);
                YardKit.Cylinder(b.parent, "RC wick " + w, V(x, floor + .35f, z), Vector3.up, .16f, .6f, Grey, Solid.None);
                ClockLamp(b.parent, "Cue wick " + w, V(x, floor + .85f, z), .4f, t => RC.WickCue(t, round.Seed, wick));
            }
        }

        // ③ The organ: the case and the deck over it, the screens either side, the pipe towers, the pedals.
        static void Organ(CourseBuilder b)
        {
            float organ = F(RC.OrganZ), back = F(RC.OrganBackZ), deck = F(RC.DeckY), half = F(RC.DeckHalf), half2 = F(RC.HallHalf), deep = F(RC.DeepY);
            float nave = F(RC.NaveY), pipeOut = F(RC.PipeOut), pipeTop = F(RC.PipeTop), gutter = F(RC.GutterZ0), rail = F(RC.RailThick);
            Block(b, "RC organ case", -half, half, deep, deck - SlabDeep, organ, back);
            Slab(b, Names.Deck, -half, half, organ, gutter, deck);
            // The nave ends at the organ: screens either side of the case, as tall as the pipes.
            Block(b, "RC organ screen W", -half2, -half, deep, pipeTop, organ, organ + .6f);
            Block(b, "RC organ screen E", half, half2, deep, pipeTop, organ, organ + .6f);
            // The pipe towers flanking the deck, and their pipes (pictures).
            Block(b, "RC pipe tower W", -pipeOut, -half, deck - SlabDeep, pipeTop, organ, back);
            Block(b, "RC pipe tower E", half, pipeOut, deck - SlabDeep, pipeTop, organ, back);
            foreach (int s in new[] { -1, 1 })
                for (int i = 0; i < 6; i++)
                {
                    float x = s * (half + .5f + i * .62f), foot = nave + 1f, head = pipeTop - 1f - Mathf.Abs(i - 2.5f) * 1.1f;
                    YardKit.Cylinder(b.parent, "RC organ pipe", V(x, (foot + head) * .5f, organ - .35f), Vector3.up, .5f, head - foot, Grey, Solid.None);
                }
            // The case's face: its panels, the console over the pedals (pictures).
            Picture(b, "RC organ console", V(-half + .5f, nave + 1.6f, organ - .25f), V(half - .5f, nave + 2.2f, organ));
            // The deck's balustrades where the towers end, along the south page to the gutter.
            Rail(b, "RC deck rail W", -half, -half + rail, back, gutter, deck);
            Rail(b, "RC deck rail E", half - rail, half, back, gutter, deck);
            for (int p = 0; p < RC.PedalCount; p++) Pedal(b, p);
        }

        // Pedal p: a plate PedalLift over the nave (a step), its root (ChapelPedal) at its middle; its lamp and its charge bar
        // on the case's face over it; the updraft's picture, a pole up its middle while it blows.
        static void Pedal(CourseBuilder b, int p)
        {
            float nave = F(RC.NaveY), lift = F(RC.PedalLift), x = F(RC.PedalX[p]), hx = F(RC.PedalHalfX[p]), z0 = F(RC.PedalZ0[p]), z1 = F(RC.PedalZ1[p]);
            float organ = F(RC.OrganZ), top = F(RC.UpdraftTopHips);
            FloorNC(b, Names.Pedal(p) + " plate", x - hx, x + hx, nave, nave + lift, z0, z1);
            var root = Root(b, Names.Pedal(p), V(x, nave, (z0 + z1) * .5f));
            var pedal = root.gameObject.AddComponent<ChapelPedal>();
            var meter = YardKit.Box(b.parent, "Cue pedal charge " + p, V(x, nave + 3.1f, organ - .08f), V(2f * hx, .3f, .1f), RoyalVaultLook.CueGreen, Solid.None);
            Picture(b, "RC pedal charge frame " + p, V(x - hx - .1f, nave + 2.9f, organ - .05f), V(x + hx + .1f, nave + 3.3f, organ));
            var column = YardKit.Box(b.parent, "Cue updraft " + p, V(x, (nave + top) * .5f + .5f, (z0 + z1) * .5f), V(.12f, top - nave, .12f), RoyalVaultLook.CueGreen, Solid.None);
            pedal.Configure(p, meter.transform, column.GetComponent<Renderer>());
            Lamp(b.parent, "Cue pedal " + p, V(x, nave + 3.9f, organ - .3f), .45f, () => pedal.Cue);
        }
    }
}
