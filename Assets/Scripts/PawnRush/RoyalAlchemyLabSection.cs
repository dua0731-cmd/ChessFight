using UnityEngine;

namespace ChessFight.PawnRush
{
    // 2-7 The Royal Alchemy Lab (왕실 연금술실, R1122: structure A "the hub", devices as picked, design v0.1
    // Docs/PawnRush/PAWN_RUSH_ROYAL_ALCHEMY_LAB_DESIGN_v0.1.md; Assets/Prefabs/PawnRushSections/Mid_2-7_RoyalAlchemyLab.prefab):
    // a draft for the middle obstacle slot, grey-box. The distillery hall on a day the still runs by itself: the pawn goes
    // round the still like the spirit it makes - blown along the stem pipe by the bellows, over the pipe joints, '펑' through
    // the pipes of the athanors, up the cooling worm, past the pot stills and under the helmet's steam ring, and through
    // the forked pipes into the cooling tank and the gold receiving flask. No pieces appear (the user, 12-16): every device
    // is a machine you can see - bellows on a cam shaft, pistons, valve boards and gauges, a beam pump, pots, the helmet.
    // The prefab holds only the root (PawnRushSection + this); Awake builds the content (RoyalAlchemyLabBuilder) when it is
    // empty, as the other grey boxes do. Nobody has run it yet.
    [RequireComponent(typeof(PawnRushSection))]
    public sealed class RoyalAlchemyLabSection : MonoBehaviour
    {
        public const string Id = "Mid_2-7_RoyalAlchemyLab";
        public const string DisplayName = "왕실 연금술실";
        public const string ContentName = "Content";

        // The south door's threshold (its floor is the section's frame) and the north door over the receiving flask, 17.6 m up.
        public static readonly Vector3 Entry = Vector3.zero;
        public static readonly Vector3 Exit = new Vector3(0f, RoyalAlchemyLabBuilder.L4, RoyalAlchemyLabBuilder.ExitZ);

        [SerializeField] bool buildIfEmpty = true;

        public bool HasContent => transform.Find(ContentName) != null;

        void Awake()
        {
            if (buildIfEmpty && !HasContent) RoyalAlchemyLabBuilder.Build(this);
        }
    }
}
