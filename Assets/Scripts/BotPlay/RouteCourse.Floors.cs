using System;
using System.Collections.Generic;
using ChessFight.PawnRush;
using UnityEngine;

namespace ChessFight.BotPlay
{
    // The floors that move by a clock on the prepared ways (R1152; MovingFloor.cs): the wardrobe's two pairs of shears, the portrait
    // gallery's beam of loose boards and its walk of slats, the chapel's bridge of light, three of the alchemy lab's. Each is reckoned
    // once a game, beside it, as the first course with one is made (the bridge again if its wheel is another); till then the pieces
    // have it. -botNoFloors: always.
    public sealed partial class RouteCourse
    {
        static readonly bool NoFloors = Array.IndexOf(BotPlayConfig.Args, "-botNoFloors") >= 0;
        static MovingFloor shears, beam, louvers, stem, joints, pots;
        static LightFloor light;
        LightFloor lightMine;
        readonly List<MovingFloor> floors = new List<MovingFloor>();

        void FindFloors(PawnRushSection section)
        {
            if (NoFloors) return;
            if (section.GetComponentInChildren<RoyalWardrobeSection>(true) != null) floors.Add(shears ??= new ShearFloor());
            if (section.GetComponentInChildren<BeamBoards>(true) != null) floors.Add(beam ??= new BeamFloor());
            if (section.GetComponentInChildren<Louvers>(true) != null) floors.Add(louvers ??= new LouverFloor());
            if (section.GetComponentInChildren<RoyalAlchemyLabSection>(true) != null)
            {
                floors.Add(stem ??= new StemFloor());
                floors.Add(joints ??= new JointFloor());
                floors.Add(pots ??= new PotFloor());
            }
            foreach (var f in floors) f.Ask();
            FindLight();
        }

        // The chapel's bridge as this round's wheel has it.
        void FindLight()
        {
            if (Chapel == null || NoFloors) return;
            int seed = Chapel.Seed;
            if (lightMine != null && lightMine.Take(seed)) return;
            if (lightMine != null) floors.Remove(lightMine);
            if (light == null || !light.Take(seed)) light = new LightFloor(seed);
            floors.Add(lightMine = light);
            light.Ask();
        }

        // The one that is reckoned and has that place in it (in the section's frame; feet so high over the section's floor): where one
        // is done with another may begin.
        public MovingFloor FloorAt(Vector3 p, float feet)
        {
            FindLight();
            MovingFloor done = null;
            foreach (var f in floors)
            {
                if (f.Fault != null)
                {
                    Debug.LogWarning("[BotPlay] moving floor: " + f.Fault);
                    floors.Remove(f);
                    return null;
                }
                if (!f.Ready) continue;
                f.From(p.x, p.z, out float x, out float z);
                float high = f.HeightAt(x, z);
                if (feet < high - .7f || feet > high + 1.7f || !f.Inside(x, z)) continue;
                if (!f.Over(x, z)) return f;
                done = f;
            }
            return done;
        }
    }
}
