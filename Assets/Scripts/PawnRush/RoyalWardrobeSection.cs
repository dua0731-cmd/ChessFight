using ChessFight.Network;
using UnityEngine;

namespace ChessFight.PawnRush
{
    // The root of the royal wardrobe (왕실 옷방, R967: the grey box of level design draft v0.2,
    // Docs/PawnRush/PAWN_RUSH_ROYAL_WARDROBE_DESIGN_v0.2.md; Assets/Prefabs/PawnRushSections/Late_3-4_RoyalWardrobe.prefab):
    // a draft for the late obstacle slot (slot 5's drafts, after the vault), grey-box. The prefab holds only this root and its
    // PawnRushSection; Awake builds Content from code (RoyalWardrobeBuilder), as the vault does. Every machine moves by the
    // shared obstacle clock and the round's seed (RoyalWardrobeRules; WardrobeRound hands the seed on).
    [RequireComponent(typeof(PawnRushSection))]
    public sealed class RoyalWardrobeSection : MonoBehaviour
    {
        public const string Id = "Late_3-4_RoyalWardrobe", DisplayName = "왕실 옷방", ContentName = "Content";

        // Entry: the middle of the 12 m threshold, on the floor (RoyalWardrobeRules.EntryX: the way runs straight north from
        // it). Exit: in the gate at the far end of the robe rails, on the west landing (ExitX/Y/Z; R1055 - the King's Door is
        // gone). The prefab's stored `entry` and `exit` must equal these.
        public static readonly Vector3 Entry = new Vector3((float)RoyalWardrobeRules.EntryX, 0f, 0f),
            Exit = new Vector3((float)RoyalWardrobeRules.ExitX, (float)RoyalWardrobeRules.ExitY, (float)RoyalWardrobeRules.ExitZ);

        [Tooltip("Build the wardrobe from code when it wakes (the prefab holds only its root).")]
        [SerializeField] bool buildIfEmpty = true;

        public bool HasContent => transform.Find(ContentName) != null;

        void Awake()
        {
            if (buildIfEmpty && !HasContent) RoyalWardrobeBuilder.Build(this);
        }
    }
}
