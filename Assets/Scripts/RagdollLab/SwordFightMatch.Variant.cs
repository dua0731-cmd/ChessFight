using ChessFight.Network;
using UnityEngine;

namespace ChessFight.RagdollLab
{
    /// <summary>
    /// JY-sword-rework (2026-12-05): which version of Sword Fight this match plays (Core/SwordVariants.cs: 기본, 다듬은 판,
    /// 확장판) and the match's glue for the new versions. The match's <see cref="settings"/> are the version's: the host's
    /// rules play by them, a client's screen follows the host's (the match text's fourth part, SwordRework.Adopt in
    /// ApplyRemote), and SwordReworkNow points at them on every PC (Awake) for the pieces, the skills and the board.
    /// <list type="bullet">
    /// <item>A lobby match: LabNetLink.SwordEnter gives the room's version (<see cref="SetVariant"/>) before its round.</item>
    /// <item>Offline and in a lab room: the version last chosen with F6 during the pick (SwordFightMatch.Dev.cs), kept in
    /// PlayerPrefs.</item>
    /// </list>
    /// Classic: nothing here acts - the fields only the new versions send are never written, the text stays main's.
    /// </summary>
    public sealed partial class SwordFightMatch
    {
        /// <summary>The PlayerPrefs key of the offline choice (F6).</summary>
        public const string VariantPref = "sf_rework_variant";
        // The room gave this match its version (SetVariant): a lobby match never keeps the offline choice (ReworkRestart).
        bool variantFromRoom;

        /// <summary>JY-sword-rework: the version this match plays from the next round (LabNetLink.SwordEnter calls it with
        /// the room's mode before ResetRound; offline the development key picks it).</summary>
        public void SetVariant(SwordVariant variant)
        {
            SwordRework.Apply(settings, variant);
            variantFromRoom = true;
        }

        public SwordVariant Variant => settings.Variant;

        /// <summary>Awake: the offline choice (a lobby match's room overrides it later), and the statics the pieces, the
        /// skills and the board read the version from (they outlive the scene: cleared in OnDestroy).</summary>
        void ReworkAwake()
        {
            int saved = PlayerPrefs.GetInt(VariantPref, 0);
            if (saved == (int)SwordVariant.Retouch || saved == (int)SwordVariant.Expansion) SwordRework.Apply(settings, (SwordVariant)saved);
            SwordReworkNow.Settings = settings;
            SwordReworkNow.ClockOf = () => Clock;
            // The host's rules (its physics steps before Update rebuilds the view), a client's view.
            SwordReworkNow.LiveOf = () => Authority ? rules.Live : Live(view.Phase);
        }

        void ReworkDestroy()
        {
            // A new scene's match may already have set them (its Awake can come first).
            if (SwordReworkNow.Settings == settings) SwordReworkNow.Clear();
        }

        /// <summary>Restart: a lobby match whose room said nothing plays Classic, never this PC's offline choice; so does a
        /// lab room's client until the host's first text says otherwise (its view starts as Classic too).</summary>
        void ReworkRestart()
        {
            bool client = game != null && game.Networked && !game.Authority;
            if ((PicksBefore || client) && !variantFromRoom && settings.Rework) SwordRework.Apply(settings, SwordVariant.Classic);
        }

        /// <summary>HostView, the new versions only: what a client's screen needs of a fighter (the hurt meter, the
        /// ultimate's gauge and whether it runs, the charge's level). E locked by the clock is not "ready" on the tag.</summary>
        void ReworkView(ref SwordMatchFighter v, SwordFightPawn f)
        {
            v.Hurt = (byte)Mathf.Clamp(Mathf.RoundToInt(f.Hurt), 0, 100);
            // Floored: a client never shows ready (100) before the host's gauge is.
            v.Ult = (byte)Mathf.Clamp(Mathf.FloorToInt(f.Skills.UltGauge + 1e-3f), 0, 100);
            v.UltOn = f.Skills.UltActive;
            v.Charge = (byte)(f.Charging ? Mathf.Clamp(f.ChargeLevel, 0, 2) : 0);
            if (!SwordRework.EdgeOpen(settings, rules.Clock)) v.EReady = false;
        }

        /// <summary>ApplyRemote, the new versions only: each piece's ultimate as the host has it (the HUD, the pose).</summary>
        void ViewRework(SwordMatchState state)
        {
            foreach (var v in state.Fighters)
                if (game.Fighters.TryGetValue(v.Id, out var f) && f != null && f.Skills != null) f.Skills.ViewUlt(v.Ult, v.UltOn);
        }

        /// <summary>RingOut (host, UltGauge): the enemy credited with a fall fills its ultimate, the fallen piece a little.</summary>
        void FallUlt(SwordFightPawn fallen, ulong credit)
        {
            var tune = settings.Tune;
            if (tune == null) return;
            if (credit != 0 && game.Fighters.TryGetValue(credit, out var by) && by != null && by.Skills != null && by.Pawn.Team != fallen.Pawn.Team)
                by.Skills.AddUlt(tune.UltPerOut);
            if (fallen.Skills != null) fallen.Skills.AddUlt(tune.UltPerFall);
        }

        /// <summary>The kill credit of the new versions' hits (OnSkillFx): false for every other moment.</summary>
        static bool ReworkCause(SfFxKind kind, out SwordCause cause)
        {
            switch (kind)
            {
                case SfFxKind.ChargedHit: cause = SwordCause.Charge; return true;
                case SfFxKind.UltHit: cause = SwordCause.Ultimate; return true;
                default: cause = SwordCause.Self; return false;
            }
        }
    }
}
