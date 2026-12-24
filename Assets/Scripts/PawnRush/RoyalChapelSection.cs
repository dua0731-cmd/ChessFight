using UnityEngine;
using RC = ChessFight.Network.RoyalChapelRules;

namespace ChessFight.PawnRush
{
    // The root of the Royal Chapel (왕실 예배당, R1131: the grey box of the user's level design specification v1.0 of 12-22,
    // rebuilt on 12-23 round their own two courses, the font's whirlpool and the bridge of light -
    // Docs/PawnRush/PAWN_RUSH_ROYAL_CHAPEL_DESIGN_v1.0.md;
    // Assets/Prefabs/PawnRushSections/Late_3-6_RoyalChapel.prefab): a draft for the late obstacle slot (slot 5's drafts,
    // after the King's cabinet), grey-box. The prefab holds only this root and its PawnRushSection; Awake builds Content
    // from code (RoyalChapelBuilder), as the vault and the wardrobe do. The font's dishes, the water, the doors, the organ, the rose
    // window and the censers go by the shared obstacle clock and the round's seed (ChapelRound hands the seed on); the dishes' lean
    // and the font's jet by what the authority judges.
    [RequireComponent(typeof(PawnRushSection))]
    public sealed class RoyalChapelSection : MonoBehaviour
    {
        public const string Id = "Late_3-6_RoyalChapel", DisplayName = "왕실 예배당", ContentName = "Content";

        // Entry: the middle of the fountain court's 12 m threshold, on its floor. Exit: in the north wall's gate over the altar's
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

        // The 8 m drop rule over the whole chapel (FallDistanceRespawn.Cover, as the clock tower): off a gallery or the bridge
        // of light to the nave is 10 m, off the censers to the crossing's floor 15 m or more; either puts the faller back on
        // his checkpoint before he lands. No planned drop is as deep: from the terrace before the doors the font's water, which puts
        // whoever falls in back too, is under 7 m, the chute and the steps are walked, the jet goes up.
        public static readonly Bounds FallRuleArea = Around(new Vector3((float)RC.NaveX0 - 1f, (float)RC.DeepY - 6f, -2f),
                                                            new Vector3((float)RC.RoomIn + 1f, (float)RC.ShellTop, (float)RC.ExitZ + 2f));

        static Bounds Around(Vector3 min, Vector3 max)
        {
            var bounds = new Bounds();
            bounds.SetMinMax(min, max);
            return bounds;
        }

        void OnEnable() => ChessFight.Gameplay.FallDistanceRespawn.Cover(transform, FallRuleArea);
        void OnDisable() => ChessFight.Gameplay.FallDistanceRespawn.Uncover(transform);
    }
}
