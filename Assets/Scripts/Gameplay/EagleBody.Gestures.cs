using UnityEngine;

namespace ChessFight.Gameplay
{
    /// <summary>The eagle's own emotes, done standing (EagleBody.Play): one to answer each of a pawn's five.</summary>
    public enum EagleGesture : byte { None, Greet, Refuse, Dance, Droop, Flare }

    /// <summary>
    /// The eagle's gestures (R1151, dy 12-23: "되면 걔도 감정표현도 넣으면 좋고"), laid over the pose it stands in:
    ///   Greet    a wing lifted and waved, the head nodding, pleased
    ///   Refuse   the head shaken, drawn up and turned away, the wings shrugged; then still, and one brow climbs: displeased
    ///   Dance    from one foot to the other, the wings half out and flapping in turn, the tail wagging
    ///   Droop    the head and the wings let down, sorry for it
    ///   Flare    both wings thrown wide, the beak open, the crest up, shaking with it
    /// </summary>
    public partial class EagleBody
    {
        static readonly float[] GestureTimes = { 0f, 2.8f, 3.7f, 4.4f, 3.4f, 2.6f };
        // (Refuse: s until the head is still again; the brow climbs after that, 1.4 to 2 s on)
        const float RefuseStill = 1.45f, RefusePace = 2.05f;
        static readonly EagleMood[] GestureMoods = { EagleMood.Calm, EagleMood.Happy, EagleMood.Displeased, EagleMood.Happy, EagleMood.Sorry, EagleMood.Angry };

        EagleGesture gesture;
        float gestureAt;

        /// <summary>The gesture it is making (None: none, or it is over).</summary>
        public EagleGesture Gesture => gesture != EagleGesture.None && Time.time - gestureAt < GestureTimes[(int)gesture] ? gesture : EagleGesture.None;

        /// <summary>Starts a gesture and the face that goes with it.</summary>
        public void Play(EagleGesture g)
        {
            gesture = g;
            gestureAt = Time.time;
            float lasts = GestureTimes[(int)g] - 0.25f;
            if (g == EagleGesture.Refuse) Glare(lasts, RefusePace);
            else if (g != EagleGesture.None) Show(GestureMoods[(int)g], lasts);
        }

        /// <summary>Lets it be (it is getting on with something else).</summary>
        public void StopGesture()
        {
            if (Gesture != EagleGesture.None) flashTill = Time.time;
            gesture = EagleGesture.None;
        }

        /// <summary>The gesture's part of a standing pose: the bones in `b`, and the body lifted (m), pitched and rolled
        /// (degrees) by it. Nothing when it makes none.</summary>
        public void AddGesture(ref Bird b, ref float lift, ref float pitch, ref float roll)
        {
            EagleGesture g = Gesture;
            if (g == EagleGesture.None) return;
            float t = Time.time - gestureAt, all = GestureTimes[(int)g];
            float w = Mathf.SmoothStep(0f, 1f, t / 0.35f) * Mathf.SmoothStep(0f, 1f, (all - t) / 0.5f);
            switch (g)
            {
                case EagleGesture.Greet:
                {
                    float wave = Mathf.Sin(t * Mathf.PI * 2f * 1.9f);
                    Unfold(ref b, false, w, 34f + 13f * wave, 0.86f);
                    b.handRaiseR += (12f + 20f * Mathf.Sin(t * Mathf.PI * 2f * 1.9f - 0.9f)) * w;
                    float nod = Mathf.Max(0f, Mathf.Sin(t * Mathf.PI * 2f * 0.95f));
                    b.neckPitch += (-10f + 15f * nod) * w;
                    b.headRoll += 8f * w;
                    roll += 5f * w;
                    break;
                }
                case EagleGesture.Refuse:
                {
                    float no = w * (1f - Mathf.SmoothStep(0f, 1f, (t - RefuseStill + 0.45f) / 0.45f)), shake = Mathf.Sin(t * Mathf.PI * 2f * 2.3f) * no;
                    b.headYaw += 25f * shake;
                    b.neckYaw *= 1f - 0.7f * no;
                    b.neckPitch -= 9f * no;
                    b.raiseL += 12f * no; b.raiseR += 12f * no;
                    b.tailYaw += 7f * shake;
                    pitch -= 4f * no;
                    break;
                }
                case EagleGesture.Dance:
                {
                    // (a step each half second, down on the beat)
                    float step = Mathf.Sin(t * Mathf.PI * 2f), hop = Mathf.Abs(step), flap = Mathf.Sin(t * Mathf.PI * 4f);
                    Unfold(ref b, true, w, 8f + 26f * Mathf.Max(0f, step) + 9f * flap, 0.62f);
                    Unfold(ref b, false, w, 8f + 26f * Mathf.Max(0f, -step) + 9f * flap, 0.62f);
                    lift += 0.075f * hop * w;
                    roll += 9f * step * w;
                    b.stepL += 0.12f * Mathf.Max(0f, -step) * w;      // (the foot on the high side comes up)
                    b.stepR += 0.12f * Mathf.Max(0f, step) * w;
                    b.neckYaw = Mathf.Lerp(b.neckYaw, 20f * step, w);
                    b.headRoll += 13f * step * w;
                    b.neckPitch += (-8f + 12f * hop) * w;
                    b.tailYaw += 15f * step * w;
                    b.jaw += 7f * hop * w;
                    break;
                }
                case EagleGesture.Droop:
                {
                    float sigh = Mathf.Sin(t * Mathf.PI * 2f * 0.45f);
                    b.neckPitch += (17f + 3f * sigh) * w;
                    b.headRoll += 9f * w;
                    b.sweep -= 9f * w;                                // (the folded wings hang)
                    b.tailPitch += 4f * w;
                    b.breath += 2.5f * sigh * w;
                    lift -= 0.05f * w;
                    pitch += 7f * w;
                    break;
                }
                case EagleGesture.Flare:
                {
                    float tremble = Mathf.Sin(t * 47f), beat = Mathf.Sin(t * Mathf.PI * 2f * 1.6f);
                    Unfold(ref b, true, w, 38f + 9f * beat + 1.6f * tremble, 1f);
                    Unfold(ref b, false, w, 38f + 9f * beat - 1.6f * tremble, 1f);
                    b.handRaiseL += (14f + 9f * beat) * w; b.handRaiseR += (14f + 9f * beat) * w;
                    b.spread += 9f * w;
                    b.neckPitch += (-20f + 9f * Mathf.Max(0f, beat)) * w;
                    b.neckYaw *= 1f - w;
                    b.headYaw += 2.5f * tremble * w;
                    b.tailSpread += 4f * w;
                    pitch += 9f * w;
                    lift += 0.03f * w;
                    break;
                }
            }
        }
    }
}
