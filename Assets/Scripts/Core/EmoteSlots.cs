namespace ChessFight.Network
{
    /// <summary>
    /// The emote keys in the game (R967; the user: "리그 오브 레전드처럼 Ctrl+1, Ctrl+2, Ctrl+3, Ctrl+4로 감정표현"): which
    /// of a piece's emotes each key plays, and how an emote travels in a skill moment. No Unity in here, so the table is
    /// tested on its own (NetworkCoreTests "R967 emote keys").
    ///
    /// Every piece that has emotes has five, in one order (Docs/Project/EMOTES.md §3.1, the catalogs in
    /// RagdollLab/Emotes): 0 the free basic one, 1 taunt, 2 joy (a dance that loops), 3 dismay, 4 rage. The king has none
    /// yet (no script, and no king in Pawn Rush). A key is a slot, 1-based (Ctrl+1 is slot 1); <see cref="Keys"/> says
    /// which emote each slot plays - change that line alone to move the emotes between the keys.
    /// </summary>
    public static class EmoteSlots
    {
        /// <summary>Emotes a piece has (the catalogs' length).</summary>
        public const int PerPiece = 5;

        public const int Basic = 0, Taunt = 1, Joy = 2, Dismay = 3, Rage = 4;

        /// <summary>Slot n (Ctrl+n) plays emote Keys[n - 1]. Ctrl+1 the basic one, then taunt, joy, dismay, rage.</summary>
        static readonly int[] Keys = { Basic, Taunt, Joy, Dismay, Rage };

        /// <summary>How many emote keys there are (Ctrl+1 .. Ctrl+Count).</summary>
        public static int Count => Keys.Length;

        public static bool IsValid(int slot) => slot >= 1 && slot <= Keys.Length;

        /// <summary>The emote (0 .. PerPiece - 1) slot <paramref name="slot"/> plays, -1 for no such slot.</summary>
        public static int EmoteOf(int slot) => IsValid(slot) ? Keys[slot - 1] : -1;

        /// <summary>The pieces with emotes: all but the king.</summary>
        public static bool HasEmotes(PieceKind kind) => ChessPieces.IsValid((int)kind) && kind != PieceKind.King;

        /// <summary>R1220, the emote wheel: which of <paramref name="places"/> places round the circle (0 at the top, then
        /// clockwise) a pointer that far right and up of the middle is at; -1 inside <paramref name="still"/> of the middle.</summary>
        public static int PlaceAt(float right, float up, int places, float still)
        {
            if (places < 1 || right * right + up * up < still * still) return -1;
            double turn = System.Math.Atan2(right, up) / (2.0 * System.Math.PI);
            return ((int)System.Math.Round(turn * places) + places) % places;
        }

        // In a skill moment (SkillFxKind.Emote) the emote rides in its count, a byte: the piece times 8 plus the emote.
        const int PieceStride = 8;

        public static int Pack(PieceKind kind, int emote) => (int)kind * PieceStride + emote;

        /// <summary>A moment's count back to a piece and an emote; false for one that names no emote of a piece that has
        /// them (a newer PC's emote this one does not know).</summary>
        public static bool Unpack(int packed, out PieceKind kind, out int emote)
        {
            kind = (PieceKind)(packed / PieceStride);
            emote = packed % PieceStride;
            return packed >= 0 && HasEmotes(kind) && emote < PerPiece;
        }
    }
}
