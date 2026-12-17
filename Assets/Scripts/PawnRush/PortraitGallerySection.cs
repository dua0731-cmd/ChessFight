using UnityEngine;

namespace ChessFight.PawnRush
{
    // The root of the royal portrait gallery (왕실 초상화 회랑, R1066 design v0.1, R1068 grey box;
    // Assets/Prefabs/PawnRushSections/Mid_2-6_PortraitGallery.prefab): a draft for the middle obstacle slot (slot 3's
    // drafts), grey-box. The palace's long gallery on the morning a new king's portrait is hung: the workshop's carried
    // frames, the revolving portrait door, the keepers' eye holes on the servants' stair, the restorer's seesaw scaffold, the
    // picture store's hanging racks, the boards moved along the frame beam, the skylight's louvers, the portrait rooms (the
    // catch-up stretch: which portrait of each partition is a door is the section's seed). The prefab holds only this root
    // and its PawnRushSection; Awake builds Content from code (PortraitGalleryBuilder), as the knight stables do. Design:
    // Docs/PawnRush/PAWN_RUSH_PORTRAIT_GALLERY_DESIGN_v0.1.md; numbers: ArtSource/PawnRush/PortraitGallery/portrait_gallery_layout.py.
    [RequireComponent(typeof(PawnRushSection))]
    public sealed class PortraitGallerySection : MonoBehaviour
    {
        public const string Id = "Mid_2-6_PortraitGallery", DisplayName = "왕실 초상화 회랑", ContentName = "Content";

        // Entry: the foyer's threshold. Exit: through the north wall under the equestrian portrait, on the end balcony.
        public static readonly Vector3 Entry = Vector3.zero, Exit = new Vector3(0f, PortraitGalleryBuilder.SkyY, PortraitGalleryBuilder.ExitZ);

        [Tooltip("Build the gallery from code when it wakes (the prefab holds only its root).")]
        [SerializeField] bool buildIfEmpty = true;

        public bool HasContent => transform.Find(ContentName) != null;

        void Awake()
        {
            if (buildIfEmpty && !HasContent) PortraitGalleryBuilder.Build(this);
        }
    }
}
