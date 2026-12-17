using UnityEngine;

namespace ChessFight.PawnRush
{
    // The root of the royal clock tower (왕실 시계탑, R1074 structure A, R1078 design v0.2, R1082 grey box;
    // Assets/Prefabs/PawnRushSections/Mid_2-2_RoyalClockTower.prefab): a draft for the middle obstacle slot (slot 3's
    // drafts), grey-box. The palace clock tower on the day the noon chime is tested, the whole tower ticking with one
    // pendulum: in at the south door past the pendulum, up the stair, along the winding drums, up the oiler's ladders, along
    // the bell frame's beams through the great bell's ring, up the louvres, over the noon chime hammers at the top (the
    // catch-up stretch: which lever of each row is loose is the section's seed - ChimeHammers is the ISectionPart), down
    // the north dial's numerals ahead of the minute hand and over the bridge to the upper palace.
    // The prefab holds only this root and its PawnRushSection; Awake builds Content from code (RoyalClockTowerBuilder), as
    // the royal kitchen does. Design: Docs/PawnRush/PAWN_RUSH_ROYAL_CLOCK_TOWER_DESIGN_v0.2.md; numbers:
    // ArtSource/PawnRush/RoyalClockTower/royal_clock_tower_layout.py (the builder's constants are the reference since R1082).
    [RequireComponent(typeof(PawnRushSection))]
    public sealed class RoyalClockTowerSection : MonoBehaviour
    {
        public const string Id = "Mid_2-2_RoyalClockTower", DisplayName = "왕실 시계탑", ContentName = "Content";

        // Entry: the clock yard's gate, on the ground. Exit: the north end of the bridge to the upper palace.
        public static readonly Vector3 Entry = Vector3.zero,
            Exit = new Vector3(0f, RoyalClockTowerBuilder.ExitY, RoyalClockTowerBuilder.ExitZ);

        [Tooltip("Build the clock tower from code when it wakes (the prefab holds only its root).")]
        [SerializeField] bool buildIfEmpty = true;

        public bool HasContent => transform.Find(ContentName) != null;

        void Awake()
        {
            if (buildIfEmpty && !HasContent) RoyalClockTowerBuilder.Build(this);
        }
    }
}
