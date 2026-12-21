using UnityEngine;

namespace ChessFight.PawnRush
{
    // 3-3 The King's cabinet (국왕 집무실, R1111: structure A "the document well", devices as picked, design v0.1
    // Docs/PawnRush/PAWN_RUSH_KINGS_CABINET_DESIGN_v0.1.md; Assets/Prefabs/PawnRushSections/Late_3-5_KingsCabinet.prefab): a
    // draft for the late obstacle slot (slot 5's drafts), grey-box. The King's office on the day of petitions: the pawn is
    // handled like a petition - queued at the belts, taken in at a counter hatch, sorted on flip boards, inked, read out on
    // a notice scroll and sent up the document well in a department basket to the King's room. No pieces appear (the
    // user, 12-16: "기물이 나오지 않게"): every device is a machine you can see - the number board and its floor shafts, a
    // cam shaft, turntables, an ink cart on a ceiling rail and a blotter, clockwork reels, winches.
    // R1126 (12-21, the user: "회색 상자로 인게임에 구현해줘."): rebuilt as the redesign's option A, one round registry hall
    // with the document tower in its middle and eight new machines (KingsCabinetHall, KingsCabinetBuilder.Hall.cs); the
    // design doc's top section describes it.
    // The prefab holds only the root (PawnRushSection + this); Awake builds the content (KingsCabinetBuilder) when it is
    // empty, as the other grey boxes do. Nobody has run it yet.
    [RequireComponent(typeof(PawnRushSection))]
    public sealed class KingsCabinetSection : MonoBehaviour
    {
        public const string Id = "Late_3-5_KingsCabinet";
        public const string DisplayName = "국왕 집무실";
        public const string ContentName = "Content";

        // The vestibule's threshold (its floor is the section's frame) and the King's door, 22 m up in the round hall's north
        // wall (R1126, 12-21: the round registry hall, KingsCabinetHall).
        public static readonly Vector3 Entry = KingsCabinetHall.Entry;
        public static readonly Vector3 Exit = KingsCabinetHall.Exit;

        [SerializeField] bool buildIfEmpty = true;

        public bool HasContent => transform.Find(ContentName) != null;

        void Awake()
        {
            if (buildIfEmpty && !HasContent) KingsCabinetBuilder.Build(this);
        }
    }
}
