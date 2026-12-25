using System;
using System.Collections.Generic;
using ChessFight.PawnRush;
using UnityEngine;

namespace ChessFight.BotPlay
{
    // The floors that move by a clock on the prepared ways (R1152; MovingFloor.cs): the wardrobe's two pairs of shears, the portrait
    // gallery's beam of loose boards and its walk of slats. Each is reckoned once a game, beside it, as the first course with
    // one is made; till then the pieces have it. -botNoFloors: always.
    public sealed partial class RouteCourse
    {
        static readonly bool NoFloors = Array.IndexOf(BotPlayConfig.Args, "-botNoFloors") >= 0;
        static MovingFloor shears, beam, louvers;
        readonly List<MovingFloor> floors = new List<MovingFloor>();

        void FindFloors(PawnRushSection section)
        {
            if (NoFloors) return;
            if (section.GetComponentInChildren<RoyalWardrobeSection>(true) != null) floors.Add(shears ??= new ShearFloor());
            if (section.GetComponentInChildren<BeamBoards>(true) != null) floors.Add(beam ??= new BeamFloor());
            if (section.GetComponentInChildren<Louvers>(true) != null) floors.Add(louvers ??= new LouverFloor());
            foreach (var f in floors) f.Ask();
        }

        // The one that is reckoned and has that place in it (its own frame: the section's; feet so high over the section's floor).
        public MovingFloor FloorAt(Vector3 p, float feet)
        {
            foreach (var f in floors)
            {
                if (f.Fault != null)
                {
                    Debug.LogWarning("[BotPlay] moving floor: " + f.Fault);
                    floors.Remove(f);
                    return null;
                }
                if (f.Ready && f.Inside(p.x, p.z) && feet > f.Height - .7f && feet < f.Height + 1.7f) return f;
            }
            return null;
        }
    }
}
