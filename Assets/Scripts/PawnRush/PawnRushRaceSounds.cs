using ChessFight.Game;
using ChessFight.Gameplay;
using ChessFight.Network;
using UnityEngine;

namespace ChessFight.PawnRush
{
    // R1020 (user 12-05: "아직 적용되지 않은 SFX나 BGM" → "전부 적용시켜줘"): two of the race's moments that had no sound, from
    // the user's ElevenLabs takes (Resources/PawnRushMiniGameSfx, cut by ArtSource/PawnRush/Sfx/bake_minigame.py), both flat
    // (2D). The other two new ones, the crown platform and the winner, are CrownFinish's (CrownFinish.Sound.cs).
    //
    //   the go          sfx_start_go, a short swell into one brass horn blast, on every PC as the race goes: the
    //                   moment the race music starts (PawnRushRoundMusic) - the round built, the loading screen gone,
    //                   no winner yet. A round that starts again in the scene sounds it again. (Not where MatchCount counts: R1234.)
    //   a checkpoint    sfx_checkpoint, two glockenspiel notes, only for the player whose pawn it is (as the fall and
    //                   the return, PawnRushFallNotice) and only for a checkpoint further on than any before: not one
    //                   already passed or behind it (a respawn puts the pawn back on one, which reports it again), not
    //                   another team's (CourseCheckpoint.Team), not one reported before the race goes (only noted).
    //
    // Nothing is sent: every PC hears the course's checkpoints for every pawn (a client's puppets pass the same triggers,
    // R502), and only its own pawn's count here.
    [DisallowMultipleComponent]
    public sealed class PawnRushRaceSounds : MonoBehaviour
    {
        const float CheckpointVolume = .7f;

        PawnRushRound round;
        bool racing;
        int best = int.MinValue;
        ICharacterDriver bestFor;

        void Awake() => round = GetComponent<PawnRushRound>();
        void OnEnable() => Checkpoint.Reached += OnCheckpoint;

        void OnDisable()
        {
            Checkpoint.Reached -= OnCheckpoint;
            racing = false;
        }

        void Update()
        {
            if (round == null) return;
            var finish = round.Finish;
            // (R1148: on "출발!", not as the screen opens for the 3, 2, 1)
            bool now = round.HasBuilt && !LoadingScreenView.Showing && (finish == null || finish.Winner == PawnRushFinish.None && !finish.CountingIn);
            // (R1234: with 3, 2, 1 up, its word sounds the start - MatchCount; this is for a start nobody counts)
            if (now && !racing && !MatchCount.Counting) ArenaFx.Sfx("sfx_start_go", SectionSoundGate.EarOr(transform.position), twoD: true);
            racing = now;
        }

        // From a trigger callback: only a sound, nothing moves (HANDOFF rule 14).
        void OnCheckpoint(ICharacterDriver who, Checkpoint checkpoint)
        {
            var me = MiniGameBase.LocalDriver;
            if (who == null || checkpoint == null || who != me) return;
            // a new pawn of this PC (a rebuilt round, a takeover): counted afresh
            if (bestFor != me) { bestFor = me; best = int.MinValue; }
            if (checkpoint.Order <= best) return;
            var spots = checkpoint.GetComponent<CourseCheckpoint>();
            if (spots != null && !spots.Shared && spots.Team != MissionStation.LocalTeam) return;
            best = checkpoint.Order;
            if (!racing) return;
            var target = who.FollowTarget;
            ArenaFx.Sfx("sfx_checkpoint", target != null ? target.position : checkpoint.transform.position, twoD: true,
                        volume: CheckpointVolume);
        }
    }
}
