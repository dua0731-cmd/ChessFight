using System;
using System.Collections.Generic;
using ChessFight.PawnRush;
using UnityEngine;

namespace ChessFight.BotPlay
{
    // The floors that move by a clock on the prepared ways (R1152; MovingFloor.cs): the wardrobe's two pairs of shears, the portrait
    // gallery's beam of loose boards and its walk of slats, the chapel's bridge of light. Each is reckoned once a game, beside it, as
    // the first course with one is made (the bridge again if its wheel is another); till then the pieces have it. -botNoFloors: always.
    public sealed partial class RouteCourse
    {
        static readonly bool NoFloors = Array.IndexOf(BotPlayConfig.Args, "-botNoFloors") >= 0;
        static MovingFloor shears, beam, louvers;
        static LightFloor light;
        LightFloor lightMine;
        readonly List<MovingFloor> floors = new List<MovingFloor>();

        void FindFloors(PawnRushSection section)
        {
            if (NoFloors) return;
            if (section.GetComponentInChildren<RoyalWardrobeSection>(true) != null) floors.Add(shears ??= new ShearFloor());
            if (section.GetComponentInChildren<BeamBoards>(true) != null) floors.Add(beam ??= new BeamFloor());
            if (section.GetComponentInChildren<Louvers>(true) != null) floors.Add(louvers ??= new LouverFloor());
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

        // The one that is reckoned and has that place in it (in the section's frame; feet so high over the section's floor).
        public MovingFloor FloorAt(Vector3 p, float feet)
        {
            FindLight();
            foreach (var f in floors)
            {
                if (f.Fault != null)
                {
                    Debug.LogWarning("[BotPlay] moving floor: " + f.Fault);
                    floors.Remove(f);
                    return null;
                }
                if (feet < f.Height - .7f || feet > f.Height + 1.7f || !f.Ready) continue;
                f.From(p.x, p.z, out float x, out float z);
                if (f.Inside(x, z)) return f;
            }
            return null;
        }
    }
}
