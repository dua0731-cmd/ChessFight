using System;
using System.Collections.Generic;
using ChessFight.Gameplay;
using ChessFight.Network;
using UnityEngine;
using T = ChessFight.PawnRush.RoyalMenagerieTimes;

namespace ChessFight.PawnRush
{
    // ⑥ An orangutan's cupped palm (왕실 동물원, R1121 design v0.1 ⑥ "which hand?", the catch-up stretch). It lies open on
    // its step, flush with it (a low lip only: nobody gets a leg up from it onto the step above), and goes only with someone
    // in it: HandJoin after the first gets in it shuts (its fingers - the rim - come up; whoever got in meanwhile goes too),
    // lifts them over HandPass and sets them down - a step up if it is the orangutan's right hand, a step down if not - opens
    // (its floor goes: they are on the step) and comes back empty. Every PC starts a palm when it sees someone in it, and
    // every PC knows from the seed which hand is right, so the trip looks the same everywhere; which orangutans have shown
    // their answer is judged by the PC that simulates the characters (ObstacleClock.Authority) and sent in OrangutanHands'
    // byte. Once shown, the wrong hand goes up to the orangutan's head (scratching it) for the round. This object is the
    // palm's floor middle at home; its parent the menagerie's frame. Its arm (two bars, pictures) runs from the orangutan's
    // shoulder to the palm wherever it is (the user 12-20: "오랑우탄 모델을 형태를 갖추어").
    public sealed class OrangutanHand : RampartMover, IMenageriePicture
    {
        [SerializeField] int orang, hand;
        [SerializeField] Transform palm;   // the palm's own frame (turned to its step), under this object, which is not turned
        [SerializeField] Collider floor;
        [SerializeField] Collider[] rim = new Collider[0];
        [SerializeField] Renderer[] fingers = new Renderer[0];
        [SerializeField] Vector3 home, head, shoulder;
        [SerializeField] Transform upperArm, foreArm;

        readonly List<ILaunchable> riders = new List<ILaunchable>();
        Vector3 drop;
        bool right, judged;
        double startedAt = double.NaN, withdrawnAt = double.NaN;

        public int Orang => orang;
        public int Hand => hand;
        public bool Right => right;
        public Vector3 Home => home;
        public Vector3 Drop => drop;
        public bool Withdrawn => !double.IsNaN(withdrawnAt);   // decided (it may still finish a trip first)
        // its own clock, the last trip's start and the withdrawal on it (NaN: none) - OrangutanMotion samples its clips on them
        public double Clock => ObstacleClock.Now + phase;
        public double StartedAt => startedAt;
        public double WithdrawnAt => withdrawnAt;
        public int Riders { get; private set; }
        public int Trips { get; private set; }
        public int Delivered { get; private set; }
        public bool Moving => !double.IsNaN(startedAt) && ObstacleClock.Now - startedAt < T.HandTrip;
        public event Action<OrangutanHand> SetDown;

        public void Configure(int o, int h, Transform palmFrame, Collider palmFloor, Collider[] rimParts, Renderer[] fingerPictures, Vector3 homeFloor, Vector3 headPoint,
                              Vector3 shoulderPoint, Transform upperArmBar, Transform foreArmBar)
        {
            shoulder = shoulderPoint;
            upperArm = upperArmBar;
            foreArm = foreArmBar;
            orang = o;
            hand = h;
            palm = palmFrame;
            floor = palmFloor;
            rim = rimParts;
            fingers = fingerPictures;
            home = homeFloor;
            head = headPoint;
            drop = homeFloor;
        }

        // This round's answer (OrangutanHands, from the seed).
        public void SetTrip(Vector3 destination, bool rightOne)
        {
            drop = destination;
            right = rightOne;
        }

        public void Clear()
        {
            startedAt = double.NaN;
            withdrawnAt = double.NaN;
            judged = false;
        }

        // The orangutan has shown its answer: the wrong hand goes up to its head - once it is back from a trip it is on
        // (whoever it carries is set down first). No new trip from now on.
        public void Withdraw(double at)
        {
            if (Withdrawn) return;
            double end = double.IsNaN(startedAt) ? at : startedAt + T.HandTrip;
            withdrawnAt = Math.Max(at, end);
        }

        bool Away(double time) => Withdrawn && time >= withdrawnAt;

        protected override void Local(double time, out Vector3 offset, out Quaternion turn)
        {
            turn = Quaternion.identity;
            offset = Vector3.zero;
            if (Away(time))
            {
                offset = (head - home) * T.Ease((float)((time - withdrawnAt) / .8));
                return;
            }
            if (double.IsNaN(startedAt)) return;
            float u = (float)(time - startedAt);
            if (u < 0f || u >= T.HandTrip) return;
            offset = T.HandPath(home, drop, u) - home;
        }

        int CountRiders(List<ILaunchable> who)
        {
            var frame = palm != null ? palm : transform;
            Vector3 centre = frame.position + frame.up * .8f, half = new Vector3(T.Palm * .5f, .9f, T.Palm * .5f);
            int count = 0;
            foreach (var one in MenagerieReach.Launchables(centre, half, frame.rotation))
            {
                Vector3 local = frame.InverseTransformPoint(one.LaunchFrom);
                if (Mathf.Abs(local.x) > T.Palm * .5f || Mathf.Abs(local.z) > T.Palm * .5f || local.y < -.3f || local.y > T.HandRim + .5f) continue;
                count++;
                who?.Add(one);
            }
            return count;
        }

        protected override void FixedUpdate()
        {
            double now = ObstacleClock.Now + phase;
            float u = double.IsNaN(startedAt) ? -1f : (float)(now - startedAt);
            bool idle = u < 0f || u >= T.HandTrip;
            riders.Clear();
            Riders = Away(now) ? 0 : CountRiders(riders);
            if (idle && !Withdrawn && Riders > 0)
            {
                startedAt = now;
                judged = false;
                idle = false;
                u = 0f;
                Trips++;
            }
            bool shut = !idle && u >= T.HandJoin && u < T.HandJoin + T.HandPass;
            bool open = !idle && u >= T.HandJoin + T.HandPass;
            foreach (var c in rim) if (c != null && c.enabled != shut) c.enabled = shut;
            foreach (var f in fingers) if (f != null && f.enabled != shut) f.enabled = shut;
            if (floor != null) floor.enabled = !Away(now) && !open;
            if (!idle && !judged && u >= T.HandJoin + T.HandPass)
            {
                judged = true;
                if (ObstacleClock.Authority && Riders > 0)
                {
                    Delivered++;
                    SetDown?.Invoke(this);
                }
            }
            base.FixedUpdate();
        }

        void LateUpdate() => PosePicture(ObstacleClock.Now + phase);

        // The arm from the shoulder to the palm's outer rim, the elbow lifted over the middle (the frame's coordinates: the
        // hand's parent sits on the frame unturned).
        public void PosePicture(double time)
        {
            if (upperArm == null || foreArm == null) return;
            Vector3 palm = transform.localPosition, toShoulder = shoulder - palm;
            toShoulder.y = 0f;
            Vector3 wrist = palm + (toShoulder.sqrMagnitude > .01f ? toShoulder.normalized : Vector3.zero) * (T.Palm * .5f) + Vector3.up * .35f;
            float span = (shoulder - wrist).magnitude;
            Vector3 elbow = (shoulder + wrist) * .5f + Vector3.up * (.8f + .12f * span);
            MenagerieLimb.Pose(upperArm, shoulder, elbow, .55f);
            MenagerieLimb.Pose(foreArm, elbow, wrist, .42f);
        }

        // Edit mode only (the validation's pictures): a trip as if started `ago` seconds before `time`, or withdrawn.
        public void PretendForPicture(float ago, double time, bool withdrawn)
        {
            if (Application.isPlaying) return;
            startedAt = ago < 0f ? double.NaN : time - ago;
            withdrawnAt = withdrawn ? time - 1.0 : double.NaN;
            bool shut = ago >= T.HandJoin && ago < T.HandJoin + T.HandPass;
            foreach (var f in fingers) if (f != null) f.enabled = shut;
        }
    }

    // ⑥ The orangutans' hands together: which hand of each orangutan is right (from the section's seed, OnSection: the
    // same on every PC for the round; the C# draw is not the layout script's Python one) and, online, which orangutans have
    // shown their answer (one byte).
    public sealed class OrangutanHands : MonoBehaviour, ISectionPart, ISectionNetPart
    {
        [SerializeField] OrangutanHand[] hands = new OrangutanHand[0];   // orangutan o's hand h at [2 o + h]
        [SerializeField] int salt = 1121;

        int[] rightOf;
        int shown;

        public int Count => hands.Length;
        public OrangutanHand this[int k] => hands[k];
        public int RightOf(int o) { Ready(); return rightOf[o]; }
        public bool Shown(int o) => (shown & (1 << o)) != 0;

        public void Configure(OrangutanHand[] all) => hands = all;

        void Awake() => Ready();

        void OnEnable()
        {
            foreach (var h in hands) if (h != null) { h.SetDown -= OnSetDown; h.SetDown += OnSetDown; }
        }

        void OnDisable()
        {
            foreach (var h in hands) if (h != null) h.SetDown -= OnSetDown;
        }

        void Ready()
        {
            if (rightOf != null) return;
            Draw(1);
        }

        public void Draw(int seed)
        {
            rightOf = new int[T.Orangs];
            var rng = new SeededRandom(SeededSchedule.Hash(seed, salt));
            for (int o = 0; o < T.Orangs; o++) rightOf[o] = rng.Next(2);
            for (int k = 0; k < hands.Length; k++)
            {
                var h = hands[k];
                if (h == null) continue;
                bool right = h.Hand == rightOf[h.Orang];
                h.SetTrip(right ? T.RightDrop(h.Orang) : T.WrongDrop(h.Orang), right);
            }
        }

        public void OnSection(PawnRushSection section)
        {
            Draw(section.Seed);
            shown = 0;
            foreach (var h in hands) if (h != null) h.Clear();
        }

        void OnSetDown(OrangutanHand hand) => Show(hand.Orang, ObstacleClock.Now);

        void Show(int o, double at)
        {
            if (Shown(o)) return;
            shown |= 1 << o;
            foreach (var h in hands)
                if (h != null && h.Orang == o && !h.Right) h.Withdraw(at);
        }

        // ------------------------------------------------------------------ online

        public int NetBytes => 1;

        public void WriteNet(ref NetBlock block) => block.U8(shown & 255);

        // Not the host: the host's shown answers, for the pictures (a new round there clears them here).
        public void ReadNet(ref NetBlock block)
        {
            int bits = block.ReadU8();
            for (int o = 0; o < T.Orangs; o++)
                if ((bits & (1 << o)) != 0) Show(o, ObstacleClock.Now);
        }

        // Edit mode only: an orangutan as if it had shown its answer.
        public void PretendShown(int o, double time)
        {
            if (Application.isPlaying) return;
            Show(o, time - 1.0);
        }

        public void PretendClear()
        {
            if (Application.isPlaying) return;
            shown = 0;
            foreach (var h in hands) if (h != null) h.Clear();
        }
    }
}
