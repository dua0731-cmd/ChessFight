using UnityEngine;

namespace ChessFight.PawnRush
{
    // The royal jewel workshop (왕실 세공실, R1123: structure A "거울에 꺾이는 빛", design v0.1, grey box), mid obstacle
    // section 2-8. The prefab holds only this and its PawnRushSection; Awake builds the rest (RoyalJewelWorkshopBuilder)
    // when the prefab was saved without it.
    [RequireComponent(typeof(PawnRushSection))]
    public sealed class RoyalJewelWorkshopSection : MonoBehaviour
    {
        public const string Id = "Mid_2-8_RoyalJewelWorkshop";
        public const string DisplayName = "왕실 세공실";
        public const string ContentName = "Content";
        public static readonly Vector3 Entry = Vector3.zero;
        public static readonly Vector3 Exit = new Vector3(RoyalJewelWorkshopBuilder.ExitX, RoyalJewelWorkshopBuilder.StandY, RoyalJewelWorkshopBuilder.HallZ1);

        [SerializeField] bool buildIfEmpty = true;

        public bool HasContent => transform.Find(ContentName) != null;

        void Awake()
        {
            if (buildIfEmpty && !HasContent) RoyalJewelWorkshopBuilder.Build(this);
        }
    }
}
