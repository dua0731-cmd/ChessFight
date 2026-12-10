using ChessFight.Network;

namespace ChessFight.RagdollLab
{
    /// <summary>
    /// JY-sword-rework (2026-12-05): which version of Sword Fight this PC's match plays, for the pieces, the skills and
    /// the board that have no match of their own to ask (Core/SwordVariants.cs has the versions). SwordFightMatch sets it
    /// on every PC - the host from its settings, a client from the match text's fourth part - and clears it when it goes
    /// (statics outlive a scene). Outside a match, and in Classic, every switch reads off: Classic's code paths are the
    /// ones main runs.
    /// </summary>
    public static class SwordReworkNow
    {
        static readonly SwordTune ClassicTune = new SwordTune();

        /// <summary>The match's settings (null: no match, Classic).</summary>
        public static SwordMatchSettings Settings;
        /// <summary>The match clock now (play seconds; 0 before play).</summary>
        public static System.Func<double> ClockOf;
        /// <summary>The match is in play (Playing or SuddenDeath).</summary>
        public static System.Func<bool> LiveOf;

        public static SwordVariant Variant => Settings != null ? Settings.Variant : SwordVariant.Classic;
        /// <summary>A new version plays (not Classic).</summary>
        public static bool On => Settings != null && Settings.Rework;
        public static bool Has(SwordFeature feature) => Settings != null && Settings.Rework && Settings.Has(feature);
        public static SwordTune Tune => Settings != null && Settings.Tune != null ? Settings.Tune : ClassicTune;
        public static double Clock => ClockOf != null ? ClockOf() : 0d;
        public static bool Live => LiveOf != null && LiveOf();

        public static void Clear()
        {
            Settings = null;
            ClockOf = null;
            LiveOf = null;
        }
    }
}
