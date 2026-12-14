using System;
using System.Collections.Generic;
using UnityEngine;
using R = ChessFight.Network.RoyalWardrobeRules;
using Solid = ChessFight.PawnRush.YardKit.Solid;

namespace ChessFight.PawnRush
{
    // The royal wardrobe's perfume (R1062; the user, 12-14: something either side of every robe rail that makes whoever it
    // finds fall, and that a pawn dodges behind the robe it hangs on - "왕실 향수병"; RoyalWardrobeRules.Perfume.cs): beside
    // each rail, east and west, a scent bottle with a squeeze bulb, held up to the robes by a giant maid (the maids
    // themselves are the hall's pictures: Hall.cs). A bottle is a WardrobeSpray on a root at its nozzle, looking at the rail:
    // the trigger over its scent, its lamp, the bottle and its bulb (pictures) and the puff (a picture shown while it lasts).
    public static partial class RoyalWardrobeBuilder
    {
        public static partial class Names
        {
            // The bottle on `side` of a rail: its WardrobeSpray root, at the nozzle.
            public static string Perfume(int rail, int side) => "RW perfume " + (rail + 1) + "-" + Side(side);
            public const string PerfumeMist = "RW perfume mist", PerfumeBulb = "RW perfume bulb", PerfumeBottle = "RW perfume bottle";
            public static string PerfumeLamp(int rail, int side) => "Cue perfume " + (rail + 1) + "-" + Side(side);
        }

        // Where the bulb hangs from the nozzle, in the bottle's frame (x to the maid's right, z toward the rail).
        static readonly Vector3 BulbAt = new Vector3(2.3f, -2.7f, -2.3f);

        static void Perfume(CourseBuilder b, WardrobeRound round, int rail)
        {
            Func<int> seed = () => round.Seed;
            float y = F(R.NozzleY(rail)), z = F(R.RailZ(rail)), nozzle = F(R.NozzleX);
            // The scent's box in the bottle's frame: from the nozzle in to SprayIn inside the rail's line, as wide as the
            // line's stretch it fills, from under the lowest hem there to over a pawn on the highest robe's top.
            float reach = nozzle - F(R.RailRadius - R.SprayIn) + .4f, across = F(R.RailRadius * Math.Sin(R.SprayHalf * Math.PI / 180)) + .6f;
            float swing = F(R.RailClimb * R.SprayHalf / (R.HemTop - R.HemRise)), tall = F(R.RobeTall);
            float low = -tall * .5f - swing - F(R.SprayUnder) - .2f, high = tall * .5f + swing + F(R.PawnTall + R.SprayOver) + .2f;
            foreach (int side in Sides)
            {
                int r = rail, s = side;   // copied: the lambda keeps its own
                var root = Root(b, Names.Perfume(rail, side), V(side * nozzle, y, z), -side * 90f);
                var scent = root.gameObject.AddComponent<BoxCollider>();
                scent.isTrigger = true;
                scent.center = V(0f, (low + high) * .5f, reach * .5f - .1f);
                scent.size = V(across * 2f, high - low, reach + .2f);
                Set(root, Names.PerfumeBottle, HallMesh("perfume bottle", BottleShape), Vector3.zero, 0f);
                var bulb = Set(root, Names.PerfumeBulb, HallMesh("perfume bulb", BulbShape), BulbAt, 0f).transform;
                var mist = Set(root, Names.PerfumeMist, HallMesh("perfume mist", MistShape), Vector3.zero, 0f, false).transform;
                Lamp(root, Names.PerfumeLamp(rail, side), V(0f, .9f, -1.6f), .75f, t => R.SprayCue(r, s, t));
                root.gameObject.AddComponent<WardrobeSpray>().Configure(rail, side, seed, b.parent, mist, bulb);
            }
        }

        // A scent bottle, its nozzle's tip at the frame's origin, looking along z: a faceted flask under a metal head, the
        // nozzle forward, and the hose back to the bulb.
        static void BottleShape(Sculpt s)
        {
            var body = new[]
            {
                P(0f, -2.95f), P(.78f, -2.95f), P(.86f, -2.8f), P(1f, -2.45f), P(1f, -1.25f), P(.7f, -.85f), P(.26f, -.62f), P(.26f, -.3f), P(0f, -.3f),
            };
            s.Push(V(0f, 0f, -1.6f));
            s.Lathe(body, 8);
            s.Dark(true);
            // The head on the neck, and its little crown.
            s.Lathe(new[] { P(0f, -.32f), P(.36f, -.32f), P(.36f, .12f), P(.22f, .28f), P(0f, .28f) }, 12);
            s.Ball(V(0f, .42f, 0f), V(.16f, .16f, .16f), 8, 5);
            s.Pop();
            // The nozzle.
            s.Rod(V(0f, 0f, -1.5f), V(0f, 0f, -.1f), .11f, 8);
            s.Push(Vector3.zero, Quaternion.Euler(90f, 0f, 0f));
            s.Lathe(new[] { P(.11f, -.16f), P(.2f, -.02f), P(.2f, 0f), P(.12f, 0f) }, 10);
            s.Pop();
            // The hose.
            s.Tube(Curve(new[] { V(.3f, -.05f, -1.6f), V(1.1f, -.1f, -1.7f), V(2f, -.9f, -2f), BulbAt + V(0f, .5f, 0f) }, 5), .09f, 6);
            s.Dark(false);
        }

        // The squeeze bulb, about its middle, and its tassel.
        static void BulbShape(Sculpt s)
        {
            s.Dark(true);
            s.Ball(Vector3.zero, V(.6f, .56f, .72f), 12, 8);
            s.Dark(false);
            s.Rod(V(0f, -.5f, 0f), V(0f, -1.05f, 0f), .05f, 5);
            s.Push(V(0f, -1.05f, 0f));
            s.Lathe(new[] { P(0f, -.62f), P(.2f, -.62f), P(.13f, -.1f), P(.07f, 0f), P(0f, 0f) }, 8);
            s.Pop();
        }

        // A puff, from the nozzle at the frame's origin along z: fine lines fanning out to the robes, with their drops.
        static void MistShape(Sculpt s)
        {
            float reach = F(R.NozzleX - R.RailRadius - R.RobeThick / 2);
            float[] yaws = { -24f, -8f, 8f, 24f }, pitches = { -31f, -11f, 11f, 31f };
            int n = 0;
            foreach (float yaw in yaws)
                foreach (float pitch in pitches)
                {
                    Vector3 way = Quaternion.Euler(-pitch, yaw, 0f) * Vector3.forward;
                    float far = reach / Mathf.Max(.5f, way.z) * (.9f + .05f * (n % 3));
                    s.Rod(way * .35f, way * far, .03f, 4);
                    for (int k = 1; k <= 3; k++)
                    {
                        float at = far * (.3f + .23f * k) + .1f * (n % 2);
                        s.Ball(way * at + V(.05f * ((n + k) % 3 - 1), .06f * (k % 2), 0f), Vector3.one * (.07f + .03f * k), 6, 4);
                    }
                    n++;
                }
        }
    }
}
