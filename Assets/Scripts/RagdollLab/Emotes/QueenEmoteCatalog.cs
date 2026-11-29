namespace ChessFight.RagdollLab
{
    /// <summary>The queen's five emotes (EMOTE_SCRIPTS_QUEEN §3): the free basic one and the paid set of four.</summary>
    public enum QueenEmoteId
    {
        Spin,       // 사방 회전 (free)
        Taunt,      // 부채 너머로
        Waltz,      // 여왕의 왈츠 (joy, loops)
        Fluster,    // 잠시 실례 (dismay)
        Fury,       // 여왕의 진노 (rage)
    }

    /// <summary>
    /// What each queen emote plays: its model and manifest in Resources/Emotes/Queen (exported by
    /// ArtSource/Emotes/Queen/export_unity.py from the Blender previews, R942) and its length. The baked clip has half a
    /// second of standing before the performance, which the game skips. The dance clip is an opening
    /// (<see cref="Info.open"/>) followed by rounds; every round after the first repeats the clip's second round.
    /// </summary>
    public static class QueenEmoteCatalog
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

        public static readonly QueenEmoteId[] All =
        {
            QueenEmoteId.Spin, QueenEmoteId.Taunt, QueenEmoteId.Waltz, QueenEmoteId.Fluster, QueenEmoteId.Fury,
        };

        public static Info Of(QueenEmoteId id) => id switch
        {
            QueenEmoteId.Spin => new Info { model = "QueenEmote_Spin", label = "사방 회전", free = true, length = 176f / 30f },
            QueenEmoteId.Taunt => new Info { model = "QueenEmote_Taunt", label = "부채 너머로", length = 179f / 30f },
            QueenEmoteId.Waltz => new Info { model = "QueenEmote_Waltz", label = "여왕의 왈츠", length = 4.8f, loop = true, open = 34f / 30f },
            QueenEmoteId.Fluster => new Info { model = "QueenEmote_Fluster", label = "잠시 실례", length = 179f / 30f },
            _ => new Info { model = "QueenEmote_Fury", label = "여왕의 진노", length = 179f / 30f },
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
