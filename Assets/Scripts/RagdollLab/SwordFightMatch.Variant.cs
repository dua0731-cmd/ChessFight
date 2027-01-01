using ChessFight.Network;
using UnityEngine;

namespace ChessFight.RagdollLab
{
    /// <summary>
    /// JY-sword-rework (2026-12-05): which version of Sword Fight this match plays (Core/SwordVariants.cs: SwordVariant.Trio in
    /// every match since 2027-01-01, R1229) and the match's glue for the versions after Classic. The match's <see cref="settings"/> are the version's: the host's
    /// rules play by them, a client's screen follows the host's (the match text's fourth part, SwordRework.Adopt in
    /// ApplyRemote), and SwordReworkNow points at them on every PC (Awake) for the pieces, the skills and the board.
    /// <list type="bullet">
    /// <item>A lobby match: LabNetLink.SwordEnter gives the room's version (<see cref="SetVariant"/>) before its round.</item>
    /// <item>Offline and in a lab room: the same one (<see cref="LocalVariant"/>; no key changes it).</item>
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
        /// the room's mode before ResetRound; offline only a check does).</summary>
        public void SetVariant(SwordVariant variant)
        {
            SwordRework.Apply(settings, variant);
            variantFromRoom = true;
        }

        public SwordVariant Variant => settings.Variant;

        /// <summary>This PC's own offline version. The user, 2026-12-08 (R1025: "프로젝트에 있는 스킬 테스트 소드파이트는 내가 정한
        /// 것으로 바꾼다") and 2027-01-01 (R1229: "응 확정판은 지우고 개편판으로 전체 세팅 해줘" - LOCKED, HANDOFF §4 rule 16): the match
        /// scene alone, the skill test scene and a lab room play what the lobby plays (SwordVariant.Trio). No key changes it and
        /// F6's old PlayerPrefs choice (<see cref="VariantPref"/>) is not read. Batch runs too; the hit-feel check pins Classic
        /// itself (SwordHitFeelProbe, SetVariant then SwordFightGame.ResetRound).</summary>
        static SwordVariant LocalVariant() => SwordVariant.Trio;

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

        /// <summary>Restart: a lobby match whose room said nothing (yet), and a lab room's client, play the lobby's version; a
        /// client is put right by its host's text.</summary>
        void ReworkRestart()
        {
            bool client = game != null && game.Networked && !game.Authority;
            // (LOCKED: never Classic when the room has said nothing.)
            var mine = LocalVariant();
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
        /// ultimate's gauge and whether it runs). E locked by the clock is not "ready" on the tag.</summary>
        void ReworkView(ref SwordMatchFighter v, SwordFightPawn f)
        {
            v.Hurt = (byte)Mathf.Clamp(Mathf.RoundToInt(f.Hurt), 0, 100);
            // Floored: a client never shows ready (100) before the host's gauge is.
            v.Ult = (byte)Mathf.Clamp(Mathf.FloorToInt(f.Skills.UltGauge + 1e-3f), 0, 100);
            v.UltOn = f.Skills.UltActive;
            if (!SwordRework.EdgeOpen(settings, rules.Clock)) v.EReady = false;
        }

        /// <summary>ApplyRemote, the new versions only: each piece's ultimate as the host has it (the HUD, the pose).</summary>
        void ViewRework(SwordMatchState state)
        {
            foreach (var v in state.Fighters)
            {
                if (!game.Fighters.TryGetValue(v.Id, out var f) || f == null) continue;
                if (f.Skills != null) f.Skills.ViewUlt(v.Ult, v.UltOn);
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
                case SfFxKind.UltHit: cause = SwordCause.Ultimate; return true;
                // 2027-01-01 (the user: "틀린 것 다 고쳐줘"): each blow by the skill it is of - the third skills by their own cause
                // (told as the piece's F until then), the bishop's two (told as a fall of one's own) and the queen's E.
                case SfFxKind.KingDecreeDown: case SfFxKind.KingDecreeHit:
                case SfFxKind.RookKeepHit: case SfFxKind.KnightMoonHit: case SfFxKind.BishopShadeHit:
                case SfFxKind.QueenChainCatch: case SfFxKind.QueenChainHit:   // (caught and reeled over the edge is hers too)
                    cause = SwordCause.Third; return true;
                case SfFxKind.BishopHit:
                case SfFxKind.QueenCrownHit:
                case SfFxKind.QueenCrownParry:   // 2026-12-31: a sword of her crown strikes whoever comes near
                    cause = SwordCause.Skill; return true;
                case SfFxKind.BishopSlideHit: case SfFxKind.QueenDarkHit:
                    cause = SwordCause.Edge; return true;
                default: cause = SwordCause.Self; return false;
            }
        }
    }
}
