using UnityEngine;

namespace ChessFight.PawnRush
{
    // 1-7 The royal menagerie (왕실 동물원, R1121: structure A "across the pit to the far tier", devices as picked, ① tigers
    // on the meat lines ×1.5, design v0.1 Docs/PawnRush/PAWN_RUSH_ROYAL_MENAGERIE_DESIGN_v0.1.md;
    // Assets/Prefabs/PawnRushSections/Early_1-7_RoyalMenagerie.prefab): a draft for the early obstacle slot (slot 1's drafts),
    // grey box. Feeding time in a chess zoo under a great birdcage: the pawn crosses the tigers' lane, the elephants' fenced
    // chess board where they hunt with their trunks, climbs the wall elephant's saddle net, dives into a kangaroo's pouch over
    // the ha-ha, walks a giraffe's back and lowered neck, slips through the crabs and round the crocodiles' C bridge, and is
    // lifted step by step by the orangutans' hands - the right one - to the golden observatory (the user's first look,
    // 12-20, changed the lane, the elephants, the giraffes, the animals' shapes and the hippos to the bridge). The animals are
    // stand-in shapes for now (models later from Tripo); no easy way is built (the user, 12-09: "쉬운 길은 안할게" - the
    // design's table stays).
    // The prefab holds only the root (PawnRushSection + this); Awake builds the content (RoyalMenagerieBuilder) when it is
    // empty, as the other grey boxes do. Nobody has run it yet.
    [RequireComponent(typeof(PawnRushSection))]
    public sealed class RoyalMenagerieSection : MonoBehaviour
    {
        public const string Id = "Early_1-7_RoyalMenagerie";
        public const string DisplayName = "왕실 동물원";
        public const string ContentName = "Content";

        // The birdcage's south gate (its floor is the section's frame) and the observatory's bridge out through the north
        // bars, 13.2 m up, facing north.
        public static readonly Vector3 Entry = Vector3.zero;
        public static readonly Vector3 Exit = RoyalMenagerieTimes.Exit;

        [SerializeField] bool buildIfEmpty = true;

        public bool HasContent => transform.Find(ContentName) != null;

        void Awake()
        {
            if (buildIfEmpty && !HasContent) RoyalMenagerieBuilder.Build(this);
        }
    }
}
