namespace ChessFight.RagdollLab
{
    /// <summary>The pawn's five emotes (EMOTE_SCRIPTS §2): the free basic one and the paid set of four.</summary>
    public enum PawnEmoteId
    {
        March,      // 한 칸 행진 (free)
        FistPump,   // 주먹 불끈 (taunt)
        HopDance,   // 깡충깡충 춤 (joy, loops)
        CoverEyes,  // 눈 가리고 숨기 (dismay)
        Tantrum,    // 땅 치며 울상 (rage)
    }

    /// <summary>
    /// What each emote plays: its model in Resources/Emotes/Pawn (baked by ArtSource/Emotes/Pawn/export_unity.py from
    /// the confirmed Blender previews, R917 ~ R937) and its length. The baked clip has half a second of standing
    /// before and after the performance (the previews' lead-in), which the game skips.
    /// </summary>
    public static class PawnEmoteCatalog
    {
        public struct Info
        {
            public string model;
            public string label;
            public bool free;
            public float length;    // one performance, seconds (for a loop: one round), holds included
            public bool loop;
            public float holdAt;    // the clip stands still here (the game adds its own acting on top)...
            public float holdFor;   // ...for this long; 0 none
        }

        public const float ClipLead = 0.5f;    // standing frames before the performance in every baked clip
        public const float TantrumHold = 132f / 30f, TantrumDizzy = 0.75f;

        public static readonly PawnEmoteId[] All =
        {
            PawnEmoteId.March, PawnEmoteId.FistPump, PawnEmoteId.HopDance, PawnEmoteId.CoverEyes, PawnEmoteId.Tantrum,
        };

        public static Info Of(PawnEmoteId id) => id switch
        {
            PawnEmoteId.March => new Info { model = "PawnEmote_March", label = "한 칸 행진", free = true, length = 3.4f },
            PawnEmoteId.FistPump => new Info { model = "PawnEmote_FistPump", label = "주먹 불끈", length = 4.5f },
            PawnEmoteId.HopDance => new Info { model = "PawnEmote_HopDance", label = "깡충깡충 춤", length = 2.4f, loop = true },
            PawnEmoteId.CoverEyes => new Info { model = "PawnEmote_CoverEyes", label = "눈 가리고 숨기", length = 3.8f },
            // 5.0 s of baked motion and a dizzy hold after the forehead "콩", before the handkerchief comes out: the
            // eyes spin with the face up (the baked pose keeps it on the floor or behind the cloth).
            _ => new Info { model = "PawnEmote_Tantrum", label = "땅 치며 울상", length = 5.75f, holdAt = TantrumHold, holdFor = TantrumDizzy },
        };

        /// <summary>Emote time to the baked motion's time, without the clip's lead-in (a hold stands still).</summary>
        public static float Baked(in Info info, float t)
        {
            if (info.holdFor <= 0f || t <= info.holdAt) return t;
            return t <= info.holdAt + info.holdFor ? info.holdAt : t - info.holdFor;
        }

        /// <summary>The time in the baked clip for <paramref name="t"/> seconds into the emote. A loop's first round
        /// comes out of standing; every later round repeats the clip's second round, which loops cleanly.</summary>
        public static float ClipTime(in Info info, float t)
        {
            if (!info.loop) return ClipLead + Baked(info, t < info.length ? t : info.length);
            if (t < info.length) return ClipLead + t;
            float round = (t - info.length) % info.length;
            return ClipLead + info.length + round;
        }
    }
}
