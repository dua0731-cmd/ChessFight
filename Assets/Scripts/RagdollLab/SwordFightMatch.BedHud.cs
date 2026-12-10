using ChessFight.Game;
using ChessFight.Network;
using UnityEngine;

namespace ChessFight.RagdollLab
{
    // R1039 이어서 (사용자 12-09: "스킬 아레나 테스트 씬에도 알 수 있게 인게임 UI를 적용 시켜줘"): the Sword Fight skill test
    // beds (SwordFight_SkillTest, SwordFight_ArenaSkillTest) borrow this match's HUD for the ultimate, so what R1039 draws
    // in a match - the cast's band stamp, the plates under the clock, the chips, the warning, and the bottom right's
    // skills with the ultimate's keys - is tried there with G (gauge) and Q. The bed adds this component in HUD-only mode
    // (ForBed): no rules, no score, no camera, no hooks - Update reads the ultimates and OnGUI draws only those parts.
    // One copy of the drawing: a later change to the match's HUD shows in the beds too.
    public sealed partial class SwordFightMatch
    {
        static SwordFightGame bedGameNext;
        bool bedHud;
        PawnRushSkillFx bedRushFx;

        /// <summary>The fight is run on this PC: the match's host, or the bed offline and its host (no rules here).</summary>
        bool HudAuthority => bedHud ? game != null && game.Authority : Authority;

        /// <summary>The bed's HUD: this match's HUD drawn over the bed's game, nothing else of the match running.</summary>
        public static SwordFightMatch ForBed(GameObject host, SwordFightGame game)
        {
            bedGameNext = game;
            try { return host.AddComponent<SwordFightMatch>(); }
            finally { bedGameNext = null; }
        }

        /// <summary>Awake in HUD-only mode: true when this is the bed's HUD (the match's own Awake then does nothing).</summary>
        bool BedAwake()
        {
            if (bedGameNext == null) return false;
            bedHud = true;
            game = bedGameNext;
            return true;
        }

        /// <summary>The bed's Pawn Rush pictures (it makes and drops them as the ultimates come and go).</summary>
        public void BedRush(PawnRushSkillFx fx) => bedRushFx = fx;

        void BedUpdate()
        {
            // The bed's locked rules (SwordReworkNow, set by the bed) and always in play.
            if (SwordReworkNow.Settings != null) settings = SwordReworkNow.Settings;
            view.Phase = SwordPhase.Playing;
            rushFx = bedRushFx;
            StepUltHud();
            StepStamps();
        }

        void BedGui()
        {
            if (game == null || SwordFightSkillFilm.Rolling || LabGame.CleanView) return;
            Styles();
            float w = Screen.width, h = Screen.height, s = HudScale(h);
            GlassScale(s);
            DrawUltPlates(w, s);
            DrawDock(w, h, s, game.Local);
            if (Time.time - stampAt < stampLen) BandStamp(w, h, stampTitle, stampSub, (Time.time - stampAt) / stampLen, stampChip, stampChipTeam);
        }
    }
}
