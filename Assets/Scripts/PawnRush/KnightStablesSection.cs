using UnityEngine;

namespace ChessFight.PawnRush
{
    // The root of the knight stables (나이트 마구간, R1060 design v0.1, R1064 grey box;
    // Assets/Prefabs/PawnRushSections/Early_1-4_KnightStables.prefab): a draft for the early obstacle slot (slot 1's drafts),
    // grey-box. The royal stables on the day the king's knights ride out - a horseshoe of stable buildings round a yard: the
    // stall aisle's stretching knights, the hay bale stair, the loft's hay hatches, the training knights' L-leap over the
    // yard's ditch, the forge chimneys' sparks on the east wing's roof, the tack wall of the wing-end tower, the bucking
    // knights on the gatehouse bridge (the catch-up stretch: which knight of each row bucks is the section's seed).
    // The prefab holds only this root and its PawnRushSection; Awake builds Content from code (KnightStablesBuilder), as the
    // rooks' rampart walk does. Design: Docs/PawnRush/PAWN_RUSH_KNIGHT_STABLES_DESIGN_v0.1.md; numbers:
    // ArtSource/PawnRush/KnightStables/knight_stables_layout.py.
    [RequireComponent(typeof(PawnRushSection))]
    public sealed class KnightStablesSection : MonoBehaviour
    {
        public const string Id = "Early_1-4_KnightStables", DisplayName = "나이트 마구간", ContentName = "Content";

        // Entry: the forecourt in front of the stable block's main door. Exit: the gatehouse's north arch, on its wall-walk.
        public static readonly Vector3 Entry = Vector3.zero, Exit = new Vector3(0f, KnightStablesBuilder.TowerY, KnightStablesBuilder.ExitZ);

        [Tooltip("Build the stables from code when it wakes (the prefab holds only its root).")]
        [SerializeField] bool buildIfEmpty = true;

        public bool HasContent => transform.Find(ContentName) != null;

        void Awake()
        {
            if (buildIfEmpty && !HasContent) KnightStablesBuilder.Build(this);
        }
    }
}
