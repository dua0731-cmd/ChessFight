using UnityEngine;

namespace ChessFight.PawnRush
{
    // 1-6 The royal ice pond (왕실 얼음 연못, R1120: structure B "round the pond", devices as picked, design v0.1
    // Docs/PawnRush/PAWN_RUSH_ROYAL_ICE_POND_DESIGN_v0.1.md; Assets/Prefabs/PawnRushSections/Early_1-6_RoyalIcePond.prefab): a
    // draft for the early obstacle slot (slot 1's drafts), grey-box. The palace's winter festival on the frozen pond: the
    // pawn sleds down onto the ice, crosses the band the ice saws are cutting, rides the skating carousel over the cut lane,
    // hops the drifting floes to the pavilion and climbs its eave, runs up the glazed arch bridge to the east bank, crosses
    // the ice house's roof between the avalanches off its drift (12-22; straw mats before) and climbs the slide tower's lattice to the exit. No pieces appear: every device is
    // a machine you can see. The prefab holds only the root (PawnRushSection + this); Awake builds the content
    // (RoyalIcePondBuilder) when it is empty, as the other grey boxes do. Nobody has run it yet.
    [RequireComponent(typeof(PawnRushSection))]
    public sealed class RoyalIcePondSection : MonoBehaviour
    {
        public const string Id = "Early_1-6_RoyalIcePond";
        public const string DisplayName = "왕실 얼음 연못";
        public const string ContentName = "Content";

        // The south bank's entry yard (its floor, 4.4 m over the ice, is the section's frame) and the slide tower's exit
        // walkway on the north bank, 4.4 m higher.
        public static readonly Vector3 Entry = Vector3.zero;
        public static readonly Vector3 Exit = new Vector3(0f, RoyalIcePondTimes.DeckY - RoyalIcePondTimes.BankY, RoyalIcePondTimes.ExitZ);

        [SerializeField] bool buildIfEmpty = true;

        public bool HasContent => transform.Find(ContentName) != null;

        void Awake()
        {
            if (buildIfEmpty && !HasContent) RoyalIcePondBuilder.Build(this);
        }
    }
}
