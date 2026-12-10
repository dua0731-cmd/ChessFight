using UnityEngine;

namespace ChessFight.PawnRush
{
    // The root of the flag drill yard (깃발 연무뜰, R1065 design v0.1, R1070 grey box;
    // Assets/Prefabs/PawnRushSections/Early_1-3_FlagDrillYard.prefab): a draft for the early obstacle slot (slot 1's drafts),
    // grey-box. The guards' drill yard on the day the colours are reviewed: the recruits' drill blocks on the parade ground,
    // the halyards in the mast forest, the recruits on the net tower's nets, the colour march along the west gallery (the
    // guard rows open only for the colours), the canting crossbars of the bridge over the forest and the officers' sabre
    // arches on the reviewing stand (the catch-up stretch: which arch of each row is the honour arch is the section's seed).
    // The prefab holds only this root and its PawnRushSection; Awake builds Content from code (FlagDrillYardBuilder), as the
    // knight stables do. Design: Docs/PawnRush/PAWN_RUSH_FLAG_DRILL_YARD_DESIGN_v0.1.md; numbers:
    // ArtSource/PawnRush/FlagDrillYard/flag_drill_yard_layout.py.
    [RequireComponent(typeof(PawnRushSection))]
    public sealed class FlagDrillYardSection : MonoBehaviour
    {
        public const string Id = "Early_1-3_FlagDrillYard", DisplayName = "깃발 연무뜰", ContentName = "Content";

        // Entry: the barracks gate onto the parade ground. Exit: the terrace behind the reviewing stand, by the king's flagpole.
        public static readonly Vector3 Entry = Vector3.zero, Exit = new Vector3(0f, FlagDrillYardBuilder.StandY, FlagDrillYardBuilder.ExitZ);

        [Tooltip("Build the drill yard from code when it wakes (the prefab holds only its root).")]
        [SerializeField] bool buildIfEmpty = true;

        public bool HasContent => transform.Find(ContentName) != null;

        void Awake()
        {
            if (buildIfEmpty && !HasContent) FlagDrillYardBuilder.Build(this);
        }
    }
}
