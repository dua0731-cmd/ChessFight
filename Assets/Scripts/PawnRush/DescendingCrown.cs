using ChessFight.Gameplay;
using ChessFight.Network;
using UnityEngine;

namespace ChessFight.PawnRush
{
    /// <summary>What may keep the finish circle shut for a while (CrownFinish asks it before it lets a majority win).</summary>
    public interface IFinishGate
    {
        bool Open { get; }
        /// <summary>The race from the start again.</summary>
        void Rearm();
    }

    // R1215, trial 4 of the last stair (ThroneTrialSection.CrownHill): the crown over the hill. It hangs until more than half
    // of a team's players are in the hall, then comes down for Seconds; only once it has landed does a majority on the circle
    // win. So the match cannot end before the others have had that long to arrive, whether anybody is there to stop the
    // leaders or not, and everybody in the hall sees how long is left (dy, 12-28: whoever is behind often finds the game over
    // before getting there). It touches nobody. This object's origin is the circle's middle; the crown hangs over it.
    //
    // Every PC reads the roster and the pawns it sees and so starts the crown by itself, a moment apart at most; the host's
    // judges (CrownFinish.Authority). Who counts is CrownFinish's rule: players, not a match's bots.
    public sealed class DescendingCrown : MonoBehaviour, IFinishGate
    {
        public const float DefaultSeconds = 30f;
        /// <summary>How long it takes to come down. Tests set another; 0 lands at once.</summary>
        public static float Seconds = DefaultSeconds;
        const float Hangs = 8f, SinkSeconds = .6f, SinkDeep = 1.6f;

        [SerializeField] Vector3 hallMin, hallMax;   // the hall's inside, in this object's parent's frame
        [SerializeField] Renderer[] shut;            // shown on the circle until it is open

        double startedAt = double.NaN;
        Vector3 landed;
        bool? shownOpen;

        /// <summary>Clock time a majority was first in the hall (NaN: not yet).</summary>
        public double StartedAt => startedAt;
        public bool Open => !double.IsNaN(startedAt) && ObstacleClock.Now >= startedAt + Seconds;

        public void Configure(Vector3 insideMin, Vector3 insideMax, Renderer[] whileShut)
        {
            hallMin = insideMin;
            hallMax = insideMax;
            shut = whileShut;
        }

        public void Rearm() => startedAt = double.NaN;

        void Awake()
        {
            landed = transform.localPosition;
            Show();
        }

        void FixedUpdate()
        {
            var finish = CrownFinish.Current;
            if (!double.IsNaN(startedAt) || finish == null) return;
            if (Reached(finish, Teams.White) || Reached(finish, Teams.Black)) startedAt = ObstacleClock.Now;
        }

        bool Reached(CrownFinish finish, int team)
        {
            int inside = 0;
            foreach (var r in finish.Runners)
            {
                if (!r.Counts || r.Team != team || r.Driver == null || r.Driver.FollowTarget == null) continue;
                var p = transform.parent.InverseTransformPoint(r.Driver.FollowTarget.position);
                if (p.x >= hallMin.x && p.y >= hallMin.y && p.z >= hallMin.z && p.x <= hallMax.x && p.y <= hallMax.y && p.z <= hallMax.z) inside++;
            }
            return PawnRushFinish.Reached(inside, finish.Players(team));
        }

        void Update() => Show();

        void Show()
        {
            float since = double.IsNaN(startedAt) ? 0f : (float)(ObstacleClock.Now - startedAt);
            float left = Seconds > 0f ? Mathf.Clamp01(1f - since / Seconds) : double.IsNaN(startedAt) ? 1f : 0f;
            // Landed, it sinks into the floor: what stays is the gold circle.
            float sunk = left > 0f ? 0f : Mathf.Clamp01((since - Seconds) / SinkSeconds);
            transform.localPosition = landed + Vector3.up * (Hangs * left - SinkDeep * sunk);
            bool open = Open;
            if (shownOpen == open) return;
            shownOpen = open;
            if (shut != null) foreach (var r in shut) if (r != null) r.enabled = !open;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => Seconds = DefaultSeconds;
    }
}
