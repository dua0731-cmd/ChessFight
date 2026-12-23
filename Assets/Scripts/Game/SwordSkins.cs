using ChessFight.Network;
using UnityEngine;

namespace ChessFight.Game
{
    // R1135: the models of 꾸미기's sword skins (CourtInventory.Swords) - the fifteen swords made on seoungtest (R1133,
    // Assets/Art/SwordFightSkins, Docs/GameModes/SwordFight/SWORD_SKINS.md), each with its own colours whatever the team. Looks only: a
    // cut's reach, time and hit are the piece's own sword's.
    public static class SwordSkins
    {
        // By number: king, queen, rook, bishop, knight of each set. The hand's height over the model's lowest point: a skin is fitted to
        // its piece's own sword at the tip and the hand, only its pommel hangs lower.
        static readonly (string Name, float Knob)[] all =
        {
            ("KingSkin_JadeSeal", .1715f), ("QueenSkin_Constellation", .2021f), ("RookSkin_FrostCitadel", .2530f),
            ("BishopSkin_StainedGlass", .1200f), ("KnightSkin_ForkedLightning", .1859f),
            ("KingSkin_WhiteLion", .1579f), ("QueenSkin_MorphoWing", .1693f), ("RookSkin_PorcelainCitadel", .1650f),
            ("BishopSkin_AmethystMitre", .0862f), ("KnightSkin_PegasusWing", .1520f),
            ("KingSkin_SunMoonPeaks", .1424f), ("QueenSkin_PhoenixPeony", .0788f), ("RookSkin_HaetaeGate", .1264f),
            ("BishopSkin_CraneCloud", .1256f), ("KnightSkin_Cheollima", .1318f),
        };

        static bool Has(int item) => CourtInventory.Kind(item) == CourtInventory.Blade && item - CourtInventory.Swords < all.Length;

        /// <summary>Where its model is in Resources, with its look on; "" for what is no sword skin.</summary>
        public static string Source(int item) => Has(item) ? "SwordFightSkins/" + all[item - CourtInventory.Swords].Name : "";

        /// <summary>The hand's height over the lowest point of a skin's model.</summary>
        public static float Knob(int item) => Has(item) ? all[item - CourtInventory.Swords].Knob : .095f;

        /// <summary>A sword (a skin's model, or with item -1 the piece's own) as its piece holds it in a match
        /// (SwordFightPawn.UpdateSwordModel), but standing blade up, the hand's place at the parent's origin.</summary>
        public static GameObject Stand(GameObject model, Transform parent, PieceKind piece, int item)
        {
            float size = piece == PieceKind.King ? 1.25f : piece == PieceKind.Bishop ? 1.2f : piece == PieceKind.Rook ? .8f : piece == PieceKind.Queen ? .9f : 1f;
            float knob = Has(item) ? Knob(item) : piece == PieceKind.Rook ? .14f : .095f;
            var sword = Object.Instantiate(model, parent, false);
            foreach (var c in sword.GetComponentsInChildren<Collider>(true)) Object.Destroy(c);
            var shape = sword.GetComponentInChildren<MeshFilter>();
            float below = shape != null && shape.sharedMesh != null ? -shape.sharedMesh.bounds.min.y : .1f;
            sword.transform.localScale = Vector3.one * size;
            sword.transform.localPosition = new Vector3(0f, Mathf.Max(0f, below - knob) * size, 0f);
            return sword;
        }
    }
}
