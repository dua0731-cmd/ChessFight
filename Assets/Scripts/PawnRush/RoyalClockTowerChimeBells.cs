using System;
using System.Collections.Generic;
using ChessFight.Gameplay;
using UnityEngine;
using T = ChessFight.PawnRush.RoyalClockTowerTimes;

namespace ChessFight.PawnRush
{
    // ④ The noon chime bells swing on their gudgeon pins (왕실 시계탑, R1098, 2026-12-19; the user: "정오 종 모델링이 이상해
    // 연결부 제대로 연결해주고 상호 작용 할 수 있게 해"). Each bell hangs in its own frame ("CT chime bell <row> <side>", on the
    // pins' axis, local x) between the two arms of its yoke (ct_z3_hammers.py `hanger`); here it moves:
    //   - a pawn (or a bot) touching it - one falling past from a struck lever, one in the net under it - sets it swinging
    //     away from him, and it gives a soft note (Bumped: RoyalClockTowerSound plays it);
    //   - its hammer coming down on its crown (LeverSwing after the catch slipped) makes it shudder; from then on the hammer
    //     lies on its crown, so it only trembles, stiff and small.
    // Only a picture: no collider, nothing the course judges (a bell that held pawns over the net's KillVolume would let
    // them out of it), so each PC swings its own bells from what it sees - the strikes are the same everywhere (the
    // host's ChimeHammers state), the touches are each PC's own picture of the pawns.
    public sealed class ChimeBells : MonoBehaviour
    {
        public const float PinY = 19.65f;          // the pins' height (ct_z3_hammers.py BellPinZ)
        const float CentreDrop = .2f;              // the bell's centre under its pins
        const float Reach = .62f;                  // a pawn whose collider comes this near the bell's centre touches it
        const float Ear = 60f;                     // farther than this from the ear the bells stand still
        // free: about one swing a second, slowly dying; struck (the hammer on its crown): stiff, a quick small shiver
        const float Spring = 40f, Damping = 1.1f, Most = 10f;
        const float SpringStruck = 420f, DampingStruck = 7f, MostStruck = 3f;
        const float Bump = 55f, Shudder = 60f;     // degrees a second given by a touch, by the hammer

        [SerializeField] ChimeHammers hammers;
        [SerializeField] Transform[] bells = new Transform[0];   // [row * 2 + side]

        float[] angle, speed, hitAt;
        bool[] touched, wasStruck;
        bool seen;
        readonly Collider[] near = new Collider[32];

        // row, side, where, how hard (0 .. 1): a touch that set a bell swinging, on this PC
        public static event Action<int, int, Vector3, float> Bumped;

        public void Configure(ChimeHammers chimeHammers, Transform[] bellFrames)
        {
            hammers = chimeHammers;
            bells = bellFrames;
        }

        void Ready()
        {
            if (angle != null && angle.Length == bells.Length) return;
            int n = bells.Length;
            angle = new float[n];
            speed = new float[n];
            hitAt = new float[n];
            touched = new bool[n];
            wasStruck = new bool[n];
            for (int k = 0; k < n; k++) hitAt[k] = float.PositiveInfinity;
            seen = false;
        }

        void Update()
        {
            if (bells == null || bells.Length == 0) return;
            Ready();
            float dt = Mathf.Min(Time.deltaTime, 1f / 30f), now = Time.time;
            Vector3 middle = transform.TransformPoint(new Vector3(0f, PinY, T.RowStart(2)));
            bool heard = (SectionSoundGate.EarOr(middle) - middle).sqrMagnitude <= Ear * Ear;
            for (int k = 0; k < bells.Length; k++)
            {
                var bell = bells[k];
                if (bell == null) continue;
                int row = k / 2, side = k % 2;
                bool struck = hammers != null && hammers.Struck(row, side);
                // the hammer: its blow LeverSwing after the catch slipped (a lever already down when first seen is no blow)
                if (seen && struck && !wasStruck[k]) hitAt[k] = now + T.LeverSwing;
                if (!struck) hitAt[k] = float.PositiveInfinity;
                wasStruck[k] = struck;
                if (now >= hitAt[k])
                {
                    hitAt[k] = float.PositiveInfinity;
                    speed[k] += (UnityEngine.Random.value < .5f ? -1f : 1f) * Shudder;
                }
                if (!heard && Mathf.Abs(angle[k]) < .01f && Mathf.Abs(speed[k]) < .01f) continue;
                // a touch: swing away from whoever came against it
                if (heard)
                {
                    bool on = Touching(bell, out float side01);
                    if (on && !touched[k])
                    {
                        float push = struck ? Bump * .3f : Bump;
                        speed[k] += side01 * push;
                        Bumped?.Invoke(row, side, Centre(bell), struck ? .4f : 1f);
                    }
                    touched[k] = on;
                }
                // the swing: a damped spring about the pins, stiff once the hammer lies on the crown
                float spring = struck ? SpringStruck : Spring, damping = struck ? DampingStruck : Damping;
                speed[k] += (-spring * angle[k] - 2f * damping * speed[k]) * dt;
                angle[k] += speed[k] * dt;
                float most = struck ? MostStruck : Most;
                if (Mathf.Abs(angle[k]) > most) { angle[k] = Mathf.Sign(angle[k]) * most; speed[k] *= -.3f; }
                if (Mathf.Abs(angle[k]) < .005f && Mathf.Abs(speed[k]) < .02f) { angle[k] = 0f; speed[k] = 0f; }
                bell.localRotation = Quaternion.Euler(angle[k], 0f, 0f);
            }
            seen = true;
        }

        Vector3 Centre(Transform bell) => bell.position - transform.up * CentreDrop;

        // Whether someone (as this PC draws him) is against the bell; which way he pushes it (+1: from the north - a turn
        // about +x takes the bell's mouth south).
        bool Touching(Transform bell, out float push)
        {
            push = 1f;
            Vector3 c = Centre(bell);
            int n = Physics.OverlapSphereNonAlloc(c, Reach, near, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++)
            {
                var one = near[i].GetComponentInParent<ILaunchable>();
                if (one == null) continue;
                Vector3 at = near[i].ClosestPoint(c);
                float dz = transform.InverseTransformPoint(at).z - transform.InverseTransformPoint(c).z;
                push = dz >= 0f ? 1f : -1f;
                return true;
            }
            return false;
        }
    }
}
