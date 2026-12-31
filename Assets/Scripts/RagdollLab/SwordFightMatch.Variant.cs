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
    /// <item>Offline and in a lab room: R1025 the user's fixed version (<see cref="LocalVariant"/>; F6's version cycling is
    /// gone).</item>
    /// </list>
    /// Classic: nothing here acts - the fields only the new versions send are never written, the text stays main's.
    /// </summary>
    public sealed partial class SwordFightMatch
    {
        /// <summary>The PlayerPrefs key F6's offline choice used to be kept under (R1025: no longer read or written).</summary>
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

        /// <summary>This PC's own offline version. R1025 (2026-12-08, the user - LOCKED, HANDOFF §4 rule 16: "프로젝트에 있는
        /// 스킬 테스트 소드파이트는 내가 정한 것으로 바꾼다"): the match scene alone, the skill test scene (a copy of it) and a
        /// lab room play the user's fixed Sword Fight (SwordVariant.Final). F6 no longer changes it and F6's old PlayerPrefs
        /// choice (<see cref="VariantPref"/>) is not read. Batch runs too; the hit-feel check pins Classic itself
        /// (SwordHitFeelProbe, SetVariant then SwordFightGame.ResetRound).
        /// 2026-12-29: 개편판 (SwordVariant.Trio) in its place only while this run's development switch is on
        /// (SwordTrial: the launch option or F6 offline in a development build) - the fixed version itself is as it was.</summary>
        static SwordVariant LocalVariant() => SwordTrial.Played;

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
            // 2026-12-29: the screen says so while 개편판 plays (development builds; SwordTrialBadge).
            if (Debug.isDebugBuild && GetComponent<SwordTrialBadge>() == null) gameObject.AddComponent<SwordTrialBadge>();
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
            // R1025 (LOCKED): the user's fixed version, never Classic, when the room has said nothing (yet).
            // (2026-12-29: or 개편판 with this run's development switch on, SwordTrial. A client is put right by its host's text.)
            var mine = SwordTrial.Played;
            if ((PicksBefore || client) && !variantFromRoom && settings.Variant != mine) SwordRework.Apply(settings, mine);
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
                // 2026-12-29 (Third): a third skill's hit is credited as a skill's (the match text has no cause of its own for it).
                case SfFxKind.KingDecreeDown: case SfFxKind.KingDecreeHit:
                case SfFxKind.RookKeepHit: case SfFxKind.KnightMoonHit: case SfFxKind.BishopShadeHit: case SfFxKind.QueenChainHit:
                case SfFxKind.QueenCrownHit: case SfFxKind.QueenDarkHit:
                case SfFxKind.QueenCrownParry:   // 2026-12-31: a sword of her crown strikes whoever comes near
                    cause = SwordCause.Skill; return true;
                default: cause = SwordCause.Self; return false;
            }
        }
    }
}
