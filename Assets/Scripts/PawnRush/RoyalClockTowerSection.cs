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

        // R1098 (the 12-18 Steam build test, the user: "왕실 시계탑에서는 바닥에 데드 존이 없어"): the design's 8 m rule over the
        // whole tower, from the clock yard's gate to the bridge's end - a fall of more than 8 m (down the weight shaft, off
        // the bell frame or a drum, off the dial, from the top to the bridge) is back to the checkpoint at once. Every pawn
        // carries the rule (FallDistanceRespawn); it measures only inside an area put under it, as this one.
        public static readonly Bounds FallRuleArea = Box(
            new Vector3(RoyalClockTowerBuilder.X0 - 1f, RoyalClockTowerBuilder.SandY - 1f, -1f),
            new Vector3(RoyalClockTowerBuilder.X1 + 1f, RoyalClockTowerBuilder.RoofTop + 2f, RoyalClockTowerBuilder.ExitZ + 1f));

        static Bounds Box(Vector3 min, Vector3 max)
        {
            var b = new Bounds();
            b.SetMinMax(min, max);
            return b;
        }

        void Awake()
        {
            if (buildIfEmpty && !HasContent) RoyalClockTowerBuilder.Build(this);
        }

        void OnEnable() => ChessFight.Gameplay.FallDistanceRespawn.Cover(transform, FallRuleArea);
        void OnDisable() => ChessFight.Gameplay.FallDistanceRespawn.Uncover(transform);
    }
}
