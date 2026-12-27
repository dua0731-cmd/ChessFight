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
        // its piece's own sword at the tip and the hand, only its pommel hangs lower. Blade: where the blade comes clear of the guard, in
        // metres up the model (measured on the meshes, 12-27).
        static readonly (string Name, float Knob, float Blade)[] all =
        {
            ("KingSkin_JadeSeal", .1715f, .12f), ("QueenSkin_Constellation", .2021f, .22f), ("RookSkin_FrostCitadel", .2530f, .20f),
            ("BishopSkin_StainedGlass", .1200f, .33f), ("KnightSkin_ForkedLightning", .1859f, .21f),
            ("KingSkin_WhiteLion", .1579f, .25f), ("QueenSkin_MorphoWing", .1693f, .22f), ("RookSkin_PorcelainCitadel", .1650f, .37f),
            ("BishopSkin_AmethystMitre", .0862f, .36f), ("KnightSkin_PegasusWing", .1520f, .20f),
            ("KingSkin_SunMoonPeaks", .1424f, .18f), ("QueenSkin_PhoenixPeony", .0788f, .26f), ("RookSkin_HaetaeGate", .1264f, .17f),
            ("BishopSkin_CraneCloud", .1256f, .27f), ("KnightSkin_Cheollima", .1318f, .22f),
        };

        static bool Has(int item) => CourtInventory.Kind(item) == CourtInventory.Blade && item - CourtInventory.Swords < all.Length;

        /// <summary>Where its model is in Resources, with its look on; "" for what is no sword skin.</summary>
        public static string Source(int item) => Has(item) ? "SwordFightSkins/" + all[item - CourtInventory.Swords].Name : "";

        /// <summary>The hand's height over the lowest point of a skin's model.</summary>
        public static float Knob(int item) => Has(item) ? all[item - CourtInventory.Swords].Knob : .095f;

        /// <summary>Where a sword's blade comes clear of its guard, in metres up its model (<paramref name="item"/> -1: the piece's own).</summary>
        public static float BladeStart(PieceKind piece, int item)
        {
            if (Has(item)) return all[item - CourtInventory.Swords].Blade;
            switch (piece)
            {
                case PieceKind.King: return .15f;
                case PieceKind.Queen: return .21f;
                case PieceKind.Rook: return .11f;
                case PieceKind.Bishop: return .37f;   // over the prongs of his guard, which stand along the blade
                case PieceKind.Pawn: return .10f;
                default: return .14f;
            }
        }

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
