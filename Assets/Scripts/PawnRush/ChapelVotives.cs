using System.Collections.Generic;
using ChessFight.Gameplay;
using UnityEngine;
using RC = ChessFight.Network.RoyalChapelRules;

namespace ChessFight.PawnRush
{
    // ③ The Royal Chapel's votive candles (R1186 v5): the pins of the pinball table the wax chute is (RoyalChapelRules.Votives).
    // This object is the chute's own frame on its slope (x across, z down along it, y off it).
    //   Which sockets stand empty follows the round's seed, which comes after the chapel is built: a glass there is switched off,
    //   and the red ring in its open socket on. The same on every PC, nothing sent.
    //   A glass throws whoever touches it (the PC that simulates the characters does it); on every PC its flame leaps up and it
    //   gives a start as somebody comes to it, worked out there from where the pawns are.
    public sealed class ChapelVotives : MonoBehaviour
    {
        [SerializeField] ChapelRound round;
        [SerializeField] GameObject[] glasses = new GameObject[0];    // per socket: its glass, solid and picture
        [SerializeField] GameObject[] empties = new GameObject[0];    // per socket: what shows it is empty
        [SerializeField] Transform[] looks = new Transform[0];        // per socket: the glass's picture, about its foot
        [SerializeField] Transform[] flames = new Transform[0];       // per socket: its flame, about the wick

        readonly List<ChapelReach.Touch> touching = new List<ChapelReach.Touch>();
        readonly Dictionary<ICharacterDriver, float> thrownAt = new Dictionary<ICharacterDriver, float>();
        readonly List<ICharacterDriver> stale = new List<ICharacterDriver>();
        float[] hitAt = new float[0];
        int arranged = int.MinValue, tosses;

        int Seed => round != null ? round.Seed : 1;

        // Throws since the round began (on the PC that simulates the characters), and whom the last one threw off which glass.
        public int Thrown { get; private set; }
        public ICharacterDriver LastThrown { get; private set; }
        public int LastGlass { get; private set; } = -1;

        public void Configure(ChapelRound seed, GameObject[] stands, GameObject[] holes, Transform[] pictures, Transform[] fires)
        {
            round = seed;
            glasses = stands;
            empties = holes;
            looks = pictures;
            flames = fires;
            Arrange();
        }

        void OnEnable() => Arrange();

        void Arrange()
        {
            arranged = Seed;
            hitAt = new float[glasses.Length];
            for (int i = 0; i < glasses.Length; i++)
            {
                bool empty = RC.VotiveEmpty(arranged, i);
                hitAt[i] = -9f;
                if (glasses[i] != null && glasses[i].activeSelf == empty) glasses[i].SetActive(!empty);
                if (i < empties.Length && empties[i] != null && empties[i].activeSelf != empty) empties[i].SetActive(empty);
            }
        }

        // When (Time.time) somebody last touched glass i, on this PC.
        public float StruckAt(int i) => i < hitAt.Length ? hitAt[i] : -9f;

        // The foot of socket i on the wax, in the world.
        public Vector3 Foot(int i) => transform.TransformPoint(new Vector3((float)RC.VotiveU[i], 0f, (float)RC.VotiveW[i]));

        void FixedUpdate()
        {
            if (Seed != arranged) Arrange();
            float clock = Time.time;
            for (int i = 0; i < glasses.Length; i++)
            {
                if (RC.VotiveEmpty(arranged, i)) continue;
                var foot = Foot(i);
                ChapelReach.Round(foot, transform.up, (float)(RC.VotiveTall + RC.ThrowOver), (float)(RC.VotiveRadius + RC.ThrowReach), transform.rotation, touching);
                if (touching.Count == 0) continue;
                if (clock - hitAt[i] > .15f) hitAt[i] = clock;
                if (!ObstacleClock.Authority) continue;
                foreach (var touch in touching)
                {
                    if (thrownAt.TryGetValue(touch.Who, out float when) && clock - when < RC.ThrowAgain) continue;
                    thrownAt[touch.Who] = clock;
                    Throw(i, foot, touch);
                }
            }
            if (thrownAt.Count == 0) return;
            stale.Clear();
            foreach (var kv in thrownAt)
                if (clock - kv.Value > 2f) stale.Add(kv.Key);
            foreach (var who in stale) thrownAt.Remove(who);
        }

        void Throw(int i, Vector3 foot, ChapelReach.Touch touch)
        {
            // The side it was touched on: by the part of the body nearest the glass and by the hips behind it; dead on, by turns.
            float across = Vector3.Dot(touch.At - foot, transform.right) * .5f + Vector3.Dot(ChapelReach.Hips(touch.Who) - foot, transform.right) * .5f;
            if (Mathf.Abs(across) < .04f) across = (tosses & 1) == 0 ? 1f : -1f;
            var going = ChapelReach.Part<IMiniGamePawn>(touch.Who)?.HipsVelocity ?? Vector3.zero;
            float down = Vector3.Dot(going, transform.forward);
            ChapelReach.Launch(touch.Who, transform.TransformDirection(new Vector3(RC.VotiveSide(i, across) * (float)RC.ThrowSide, (float)RC.ThrowUp, (float)RC.ThrowDown(down))));
            tosses++;
            Thrown++;
            LastThrown = touch.Who;
            LastGlass = i;
        }

        // The flames waver; one that has thrown somebody leaps up, and its glass gives a start.
        void Update()
        {
            float clock = Time.time;
            for (int i = 0; i < flames.Length && i < hitAt.Length; i++)
            {
                float since = clock - hitAt[i], leap = since < .7f ? 1f - since / .7f : 0f, start = since < .4f ? Mathf.Exp(-7f * since) * Mathf.Cos(since * 34f) : 0f;
                if (flames[i] != null)
                    flames[i].localScale = new Vector3(1f + .5f * leap, 1f + .09f * Mathf.Sin(clock * 9f + i * 2.1f) + .05f * Mathf.Sin(clock * 23f + i) + 1.1f * leap, 1f + .5f * leap);
                if (looks[i] != null) looks[i].localScale = new Vector3(1f + .1f * start, 1f - .08f * start, 1f + .1f * start);
            }
        }
    }
}
