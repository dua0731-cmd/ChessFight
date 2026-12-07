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
    /// PlayerPrefs (a development build's; a release build plays Classic there, and so does a batch run). The pick screen
    /// names it in the new versions (SwordFightMatch.Hud.cs DrawPick).</item>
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

        /// <summary>This PC's own offline choice: F6's last one (PlayerPrefs), read in a development build only - only there
        /// can F6 set it, so a release build plays Classic offline whatever an old test left behind (review #7). Never in
        /// batch mode either (round5 classic-1): the editor's batch runs (Tools/Run-SwordHitFeel.ps1's hit-feel check, the
        /// arena stills) play a test copy that shares this editor's PlayerPrefs, and they check Classic, as on main. A batch
        /// run that wants a version sets it itself (SetVariant, then SwordFightGame.ResetRound).</summary>
        static SwordVariant LocalVariant()
        {
            int saved = Debug.isDebugBuild && !Application.isBatchMode ? PlayerPrefs.GetInt(VariantPref, 0) : 0;
            return saved == (int)SwordVariant.Retouch || saved == (int)SwordVariant.Expansion ? (SwordVariant)saved : SwordVariant.Classic;
        }

        /// <summary>JY-sword-rework: back to this PC's own offline choice (<see cref="LocalVariant"/>, else Classic) - LabNetLink's
        /// SwordExit on leaving a lab room, where a client played the host's version (Adopt). Like SetVariant it acts from the
        /// next round: call it before the round restarts. Settings already Classic, wanted Classic, are left as they are
        /// (review #10).</summary>
        public void UseLocalVariant()
        {
            variantFromRoom = false;
            var mine = LocalVariant();
            if (mine != SwordVariant.Classic || settings.Rework) SwordRework.Apply(settings, mine);
        }

        /// <summary>Awake: the offline choice (a lobby match's room overrides it later), and the statics the pieces, the
        /// skills and the board read the version from (they outlive the scene: cleared in OnDestroy).</summary>
        void ReworkAwake()
        {
            var mine = LocalVariant();
            if (mine != SwordVariant.Classic) SwordRework.Apply(settings, mine);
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
            // Every PC plans the board from its own Tune, which is never sent: a room's host plays the version's own board
            // numbers, not what an offline F5 slider left (review #5; a client's tune is fresh from Apply or Adopt).
            if (game != null && game.Networked && game.Authority && settings.Rework && settings.Tune != null)
            {
                var own = SwordRework.Tune(settings.Variant);
                settings.Tune.MoveEvery = own.MoveEvery;
                settings.Tune.BishopOut = own.BishopOut;
            }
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

        /// <summary>ApplyRemote, the new versions only: each piece's ultimate as the host has it (the HUD, the pose), and its
        /// charge, for a glow whose moments this PC missed (SwordFightPawn.ViewCharge).</summary>
        void ViewRework(SwordMatchState state)
        {
            foreach (var v in state.Fighters)
            {
                if (!game.Fighters.TryGetValue(v.Id, out var f) || f == null) continue;
                if (f.Skills != null) f.Skills.ViewUlt(v.Ult, v.UltOn);
                f.ViewCharge(v.Charge);
            }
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
