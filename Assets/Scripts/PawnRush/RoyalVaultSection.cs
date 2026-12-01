using ChessFight.Network;
using UnityEngine;

namespace ChessFight.PawnRush
{
    // The root of the royal vault (왕실 금고실, R725; R927 the concept-art rework, Docs/PawnRush/PAWN_RUSH_ROYAL_VAULT_SPEC_v3.md,
    // made the 2:30 vault of PAWN_RUSH_ROYAL_VAULT_SPEC_v5.md; R928 the one way through of PAWN_RUSH_ROYAL_VAULT_SPEC_v6.md;
    // Assets/Prefabs/PawnRushSections/Late_3-3_RoyalVault.prefab and its map-test twin
    // Assets/Prefabs/PawnRushMaps/RoyalVault.prefab): a draft for the late obstacle slot (slot 5's drafts, after the
    // observatory), grey-box. The prefab holds only this root and its PawnRushSection; Awake builds Content from code
    // (RoyalVaultBuilder), as the war room does (WarRoomSection). No kit field. Every machine's phase is a fixed constant on the
    // shared obstacle clock (RoyalVaultRules) but the great scales', which the weight standing on them moves (R928: VaultScales,
    // an ISectionNetPart - the authority steps their state and the host sends it), and the coin field's guards', who turn to and
    // shoot at the pawns they see (R958: VaultGuards, the other ISectionNetPart, the same way); the round's seed reaches only
    // the coin chute ramp's RollingSpawner, the ISectionPart PawnRushSection hands it to.
    [RequireComponent(typeof(PawnRushSection))]
    public sealed class RoyalVaultSection : MonoBehaviour
    {
        public const string Id = "Late_3-3_RoyalVault", DisplayName = "왕실 금고실", ContentName = "Content";

        // Entry: the middle of the 12 m threshold, on the floor. Exit: the end of the 4 m level past the "7" arch, on the
        // runout's floor (RoyalVaultRules.ExitX/Y/Z - (0, 9.6, 207.4) since R929; both prefabs' stored `exit` must equal it,
        // PITFALLS #68).
        public static readonly Vector3 Entry = Vector3.zero,
            Exit = new Vector3((float)RoyalVaultRules.ExitX, (float)RoyalVaultRules.ExitY, (float)RoyalVaultRules.ExitZ);

        [Tooltip("Build the vault from code when it wakes (the prefab holds only its root).")]
        [SerializeField] bool buildIfEmpty = true;

        public bool HasContent => transform.Find(ContentName) != null;

        void Awake()
        {
            if (buildIfEmpty && !HasContent) RoyalVaultBuilder.Build(this);
        }
    }
}
