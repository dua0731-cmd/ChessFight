namespace ChessFight.RagdollLab
{
    /// <summary>The bishop's five emotes (EMOTE_SCRIPTS_BISHOP §3): the free basic one and the paid set of four.</summary>
    public enum BishopEmoteId
    {
        Glide,      // 대각선 미끄러짐 (free)
        Taunt,      // 한 수 아래
        Dance,      // 종소리 지그재그 (joy, loops)
        Spill,      // 들통 (dismay)
        Fury,       // 벼락 (rage)
    }

    /// <summary>
    /// What each bishop emote plays: its model and manifest in Resources/Emotes/Bishop (exported by
    /// ArtSource/Emotes/Bishop/export_unity.py from the Blender previews, R952) and its length. The baked clip has half a
    /// second of standing before the performance, which the game skips. The dance clip is an opening
    /// (<see cref="Info.open"/>) followed by rounds; every round after the first repeats the clip's second round.
    /// </summary>
    public static class BishopEmoteCatalog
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

        public static readonly BishopEmoteId[] All =
        {
            BishopEmoteId.Glide, BishopEmoteId.Taunt, BishopEmoteId.Dance, BishopEmoteId.Spill, BishopEmoteId.Fury,
        };

        public static Info Of(BishopEmoteId id) => id switch
        {
            BishopEmoteId.Glide => new Info { model = "BishopEmote_Glide", label = "대각선 미끄러짐", free = true, length = 176f / 30f },
            BishopEmoteId.Taunt => new Info { model = "BishopEmote_Taunt", label = "한 수 아래", length = 179f / 30f },
            BishopEmoteId.Dance => new Info { model = "BishopEmote_Dance", label = "종소리 지그재그", length = 4.8f, loop = true, open = 34f / 30f },
            BishopEmoteId.Spill => new Info { model = "BishopEmote_Spill", label = "들통", length = 179f / 30f },
            _ => new Info { model = "BishopEmote_Fury", label = "벼락", length = 179f / 30f },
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
