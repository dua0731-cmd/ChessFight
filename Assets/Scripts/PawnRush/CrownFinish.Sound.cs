using ChessFight.Network;
using UnityEngine;

namespace ChessFight.PawnRush
{
    // R1020 (user 12-05: "아직 적용되지 않은 SFX나 BGM" → "전부 적용시켜줘"): the crown platform's two moments, from the user's
    // ElevenLabs takes (Resources/PawnRushMiniGameSfx, cut by ArtSource/PawnRush/Sfx/bake_minigame.py), both flat (2D):
    //
    //   on the platform   sfx_crown_step, one bright bell ding with a shimmer, the first time this PC's own pawn stands on
    //                     the platform (its runner's Self, as FixedUpdate finds it On - on every PC, host or not) while no
    //                     team has won. Once a race: stepping off and on again is quiet.
    //   the winner        sfx_race_won, two palace bells and a brass flourish, on every PC as the winner is decided (the
    //                     host's or offline own decision, or the host's word, ApplyRemote) - the moment the banner goes up,
    //                     BannerSeconds before the result scenes and their music (ResultMusic).
    //
    // Both play from the listener's place (SectionSoundGate.EarOr), so the section gate lets them through wherever this
    // player is. Nothing is sent: both follow what this PC already knows.
    public sealed partial class CrownFinish
    {
        const float SelfOnVolume = .8f;
        bool selfOnHeard;

        void HearSelfOn(bool on)
        {
            if (!on || selfOnHeard || Winner != PawnRushFinish.None || !Application.isPlaying) return;
            selfOnHeard = true;
            ArenaFx.Sfx("sfx_crown_step", SectionSoundGate.EarOr(middle), twoD: true, volume: SelfOnVolume);
        }

        void HearWinner()
        {
            if (!Application.isPlaying) return;
            ArenaFx.Sfx("sfx_race_won", SectionSoundGate.EarOr(middle), twoD: true);
        }
    }
}
