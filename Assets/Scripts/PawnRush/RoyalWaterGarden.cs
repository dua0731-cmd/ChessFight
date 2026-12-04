using UnityEngine;

namespace ChessFight.PawnRush
{
    // The root of the early obstacle section 1-1, the royal water garden v31 (Assets/Prefabs/PawnRushSections/
    // Early_1-1_RoyalWaterGarden.prefab; Docs/PawnRush/PAWN_RUSH_ROYAL_GARDEN.md). The garden 승규 님 built in Blender
    // (seoungtest, v30) ran straight north in 112 m; the user asked for it longer and folded, the big spin bar cut into
    // small ones and boats crossing sideways. The round now follows the east lock before the robot dyke.
    //
    // R400 (승규 11-04): the remodel's starting point is the v31 graybox with the Blender garden's water sheet
    // (RoyalWaterGardenBuilder). The menu ChessFight > Pawn Rush > Build Early 1-1 Royal Water Garden bakes it into the
    // prefab to be remodelled by hand there; a prefab that does not hold it yet builds it when it wakes.
    [RequireComponent(typeof(PawnRushSection))]
    public sealed class RoyalWaterGarden : MonoBehaviour
    {
        public const string Id = "Early_1-1_RoyalWaterGarden";
        public const string ContentName = "Content";

        [SerializeField] CourseKit kit;
        [Tooltip("Build the garden from code when the prefab does not hold it yet (the Build menu bakes it in).")]
        [SerializeField] bool buildIfEmpty = true;

        public CourseKit Kit => kit;
        public bool HasContent => transform.Find(ContentName) != null;

        void Awake()
        {
            if (kit == null) return;
            var content = transform.Find(ContentName);
            if (content != null) RoyalWaterGardenBuilder.CloseSideRoutes(content, kit);
            else if (buildIfEmpty) RoyalWaterGardenBuilder.Build(this);
            // R816: the big still models' far halves, on the baked dressing as it wakes (never baked into the prefab)
            content = transform.Find(ContentName);
            if (content != null && Application.isPlaying)
            {
                RoyalWaterGardenBuilder.CrestWater(content);     // 12-04: the pools run on over the weir crests (before
                                                                 // the far views, which would be copied twice)
                RoyalWaterGardenBuilder.AttachLods(content);
                RoyalWaterGardenBuilder.FountainFall(content);   // 12-04: the fountain keeps its old look, not the weirs'
            }
        }
    }
}
