using UnityEngine;

namespace ChessFight.PawnRush
{
    // The round's seed for the royal wardrobe's machines (R967): PawnRushSection hands it over when the section is
    // configured (ISectionPart), and every WardrobeMover, cue and state part reads it from here. It sits on Content.
    // A change of seed is a cut for the movers, not a motion (WardrobeMover.FollowSeed).
    public sealed class WardrobeRound : MonoBehaviour, ISectionPart
    {
        [SerializeField] int seed = 1;

        public int Seed => seed;

        public void OnSection(PawnRushSection section) => seed = section.Seed;
    }
}
