namespace ChessFight.RagdollLab
{
    /// <summary>The rook's five emotes (EMOTE_SCRIPTS_ROOK §3): the free basic one and the paid set of four.</summary>
    public enum RookEmoteId
    {
        Slide,      // 직선 쿵쿵 (free)
        Taunt,      // 철벽 자랑
        Dance,      // 성벽 축제 (joy, loops)
        Crumble,    // 와르르 (dismay)
        Fury,       // 전면 포격 (rage)
    }

    /// <summary>
    /// What each rook emote plays: its model and manifest in Resources/Emotes/Rook (exported by
    /// ArtSource/Emotes/Rook/export_unity.py from the Blender previews, R939) and its length. The baked clip has half a
    /// second of standing before and after the performance, which the game skips. The dance clip is an opening
    /// (<see cref="Info.open"/>) followed by rounds; every round after the first repeats the clip's second round.
    /// </summary>
    public static class RookEmoteCatalog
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

        public static readonly RookEmoteId[] All =
        {
            RookEmoteId.Slide, RookEmoteId.Taunt, RookEmoteId.Dance, RookEmoteId.Crumble, RookEmoteId.Fury,
        };

        public static Info Of(RookEmoteId id) => id switch
        {
            RookEmoteId.Slide => new Info { model = "RookEmote_Slide", label = "직선 쿵쿵", free = true, length = 5.7f },
            RookEmoteId.Taunt => new Info { model = "RookEmote_Taunt", label = "철벽 자랑", length = 5.9f },
            RookEmoteId.Dance => new Info { model = "RookEmote_Dance", label = "성벽 축제", length = 4.8f, loop = true, open = 0.6f },
            RookEmoteId.Crumble => new Info { model = "RookEmote_Crumble", label = "와르르", length = 6.0f },
            _ => new Info { model = "RookEmote_Fury", label = "전면 포격", length = 5.9f },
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
