using UnityEngine;

namespace ChessFight.PawnRush
{
    // The root of the royal kitchen (왕궁 주방, R1059 structure A, R1067 design v0.1, R1069 grey box;
    // Assets/Prefabs/PawnRushSections/Mid_2-5_RoyalKitchen.prefab): a draft for the middle obstacle slot (slot 3's drafts),
    // grey-box. The giants' kitchen half under the ground on a banquet day, every cook a 9 m chess piece and the pawns the
    // size of a pumpkin: down the plate dresser's racks into the scullery, through the turning pot drums, up on the pump
    // handle onto the long worktable past the choppers, carried on a chopping board over the ash pit to the range, across
    // the tossing pans, up the firewood stack onto the hearth's mantel over the loose roasts (the catch-up stretch: which
    // roast of each spit rack is loose is the section's seed), up the pot stair to the serving gallery.
    // The prefab holds only this root and its PawnRushSection; Awake builds Content from code (RoyalKitchenBuilder), as the
    // knight stables do. Design: Docs/PawnRush/PAWN_RUSH_ROYAL_KITCHEN_DESIGN_v0.1.md; numbers:
    // ArtSource/PawnRush/RoyalKitchen/royal_kitchen_layout.py (kitchen heights; the section frame is 10 m lower).
    [RequireComponent(typeof(PawnRushSection))]
    public sealed class RoyalKitchenSection : MonoBehaviour
    {
        public const string Id = "Mid_2-5_RoyalKitchen", DisplayName = "왕궁 주방", ContentName = "Content";

        // Entry: the servants' gallery's door (10 m over the kitchen floor). Exit: the serving gallery's north door.
        public static readonly Vector3 Entry = Vector3.zero,
            Exit = new Vector3(RoyalKitchenBuilder.ExitX, RoyalKitchenBuilder.ServeY - RoyalKitchenBuilder.GalleryY, RoyalKitchenBuilder.ExitZ);

        [Tooltip("Build the kitchen from code when it wakes (the prefab holds only its root).")]
        [SerializeField] bool buildIfEmpty = true;

        public bool HasContent => transform.Find(ContentName) != null;

        void Awake()
        {
            if (buildIfEmpty && !HasContent) RoyalKitchenBuilder.Build(this);
        }
    }
}
