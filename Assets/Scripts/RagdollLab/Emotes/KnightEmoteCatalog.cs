namespace ChessFight.RagdollLab
{
    /// <summary>The knight's five emotes (EMOTE_SCRIPTS_KNIGHT §3): the free basic one and the paid set of four.</summary>
    public enum KnightEmoteId
    {
        LJump,      // ㄱ자 뜀 (free)
        Joust,      // 한 판 붙자
        Dance,      // 말발굽 탭댄스 (joy, loops)
        Hay,        // 짚더미로 쏙 (dismay)
        Fury,       // 불타는 질주 (rage)
    }

    /// <summary>
    /// What each knight emote plays: its model and manifest in Resources/Emotes/Knight (exported by
    /// ArtSource/Emotes/Knight/export_unity.py from the Blender previews, R940) and its length. The baked clip has half
    /// a second of standing before and after the performance, which the game skips. The dance clip is an opening
    /// (<see cref="Info.open"/>) followed by rounds; every round after the first repeats the clip's second round.
    /// </summary>
    public static class KnightEmoteCatalog
    {
        public struct Info
        {
            public string model;
            public string label;
            public bool free;
            public float length;    // one performance, seconds (for the dance: one round)
            public bool loop;
            public float open;      // dance only: the opening before the first round
        }

        public const float ClipLead = 0.5f;

        public static readonly KnightEmoteId[] All =
        {
            KnightEmoteId.LJump, KnightEmoteId.Joust, KnightEmoteId.Dance, KnightEmoteId.Hay, KnightEmoteId.Fury,
        };

        public static Info Of(KnightEmoteId id) => id switch
        {
            KnightEmoteId.LJump => new Info { model = "KnightEmote_LJump", label = "ㄱ자 뜀", free = true, length = 3.85f },
            KnightEmoteId.Joust => new Info { model = "KnightEmote_Joust", label = "한 판 붙자", length = 5.8f },
            KnightEmoteId.Dance => new Info { model = "KnightEmote_Dance", label = "말발굽 탭댄스", length = 4.8f, loop = true, open = 0.6f },
            KnightEmoteId.Hay => new Info { model = "KnightEmote_Hay", label = "짚더미로 쏙", length = 6.0f },
            _ => new Info { model = "KnightEmote_Fury", label = "불타는 질주", length = 5.9f },
        };

        /// <summary>The time in the baked clip for <paramref name="t"/> seconds into the emote.</summary>
        public static float ClipTime(in Info info, float t)
        {
            if (!info.loop) return ClipLead + (t < info.length ? t : info.length);
            float second = info.open + info.length;     // where the second round starts
            if (t < second) return ClipLead + t;
            return ClipLead + second + (t - second) % info.length;
        }
    }
}
