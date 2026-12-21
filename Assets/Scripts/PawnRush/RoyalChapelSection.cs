using UnityEngine;
using RC = ChessFight.Network.RoyalChapelRules;

namespace ChessFight.PawnRush
{
    // The root of the Royal Chapel (왕실 예배당, R1131: the grey box of the user's level design specification v1.0 of 12-22,
    // its numbers fitted to Pawn Rush - Docs/PawnRush/PAWN_RUSH_ROYAL_CHAPEL_DESIGN_v1.0.md;
    // Assets/Prefabs/PawnRushSections/Late_3-6_RoyalChapel.prefab): a draft for the late obstacle slot (slot 5's drafts,
    // after the King's cabinet), grey-box. The prefab holds only this root and its PawnRushSection; Awake builds Content
    // from code (RoyalChapelBuilder), as the vault and the wardrobe do. The wax moves by the shared obstacle clock and the
    // round's seed (ChapelRound hands the seed on); the drums, pedals, leaves and bells by what the authority judges.
    [RequireComponent(typeof(PawnRushSection))]
    public sealed class RoyalChapelSection : MonoBehaviour
    {
        public const string Id = "Late_3-6_RoyalChapel", DisplayName = "왕실 예배당", ContentName = "Content";

        // Entry: the middle of the loft's 12 m threshold, on its floor. Exit: in the north wall's gate over the altar's
        // platform (RoyalChapelRules.ExitX/Y/Z). The prefab's stored `entry` and `exit` must equal these.
        public static readonly Vector3 Entry = new Vector3((float)RC.EntryX, (float)RC.Ground, 0f),
            Exit = new Vector3((float)RC.ExitX, (float)RC.ExitY, (float)RC.ExitZ);

        [Tooltip("Build the chapel from code when it wakes (the prefab holds only its root).")]
        [SerializeField] bool buildIfEmpty = true;

        public bool HasContent => transform.Find(ContentName) != null;

        void Awake()
        {
            if (buildIfEmpty && !HasContent) RoyalChapelBuilder.Build(this);
        }

        // The 8 m drop rule over the whole hall (FallDistanceRespawn.Cover, as the clock tower): off the organ's deck back
        // into the nave is 9 m, into the choir from the book or a bridge 19 m or more; either puts the faller back on its
        // checkpoint before it lands (the choir's kill volume catches what the rule does not). No planned drop in the
        // chapel is as deep: the chute and the steps are walked, the throws go up and on.
        public static readonly Bounds FallRuleArea = new Bounds(
            new Vector3(0f, (float)((RC.DeepY - 6 + RC.ShellTop) / 2), (float)(RC.ExitZ / 2)),
            new Vector3((float)(2 * RC.HallHalf + 2), (float)(RC.ShellTop - RC.DeepY + 6), (float)(RC.ExitZ + 4)));

        void OnEnable() => ChessFight.Gameplay.FallDistanceRespawn.Cover(transform, FallRuleArea);
        void OnDisable() => ChessFight.Gameplay.FallDistanceRespawn.Uncover(transform);
    }
}
