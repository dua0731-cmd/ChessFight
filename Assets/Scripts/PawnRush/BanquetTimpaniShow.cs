using ChessFight.Gameplay;
using UnityEngine;

namespace ChessFight.PawnRush
{
    // R1027: the timpanist plays (GrandBanquetHallBuilder.Timpani). Each arm lifts its mallet over the period - quickly
    // off the stroke, then slowly higher - and brings it down on its drum's head in the period's last tenth, at the moment
    // the head throws (its LaunchPad, on the shared clock: the same moment on every PC, nothing sent). The rising mallet is
    // the cue. The struck drum gives a little under the blow and a gilt ring runs out across its head. Pictures only, on
    // the grey box and on the dressed hall alike; the drums' colliders and throws are the builder's.
    [DefaultExecutionOrder(205)]
    public sealed class BanquetTimpaniShow : MonoBehaviour
    {
        // The stroke over a period (u: 0 just struck .. 1 the next stroke): up to Lift of the whole raise in Rebound, on to
        // the whole raise by 1 - Fall, down in the last Fall (falling faster and faster).
        const float Rebound = .14f, Lift = .62f, Fall = .1f;
        const float Raise = 68f;                                  // degrees over the stroke, at the top
        const float Give = .035f, GiveSeconds = .09f, RingSeconds = .3f;

        LaunchPad[] pads;
        Transform[] looks, rings, arms;
        float[] radii;
        Quaternion[] down;
        Transform hall;

        public int Drums => pads != null ? pads.Length : 0;
        // As last drawn: the raise of each arm (0 on its drum .. 1 at the top).
        public float[] Raised { get; private set; }

        public void Configure(LaunchPad[] padsOnHeads, Transform[] drumLooks, Transform[] strokeRings, Transform[] malletArms, float[] headRadii)
        {
            pads = padsOnHeads;
            looks = drumLooks;
            rings = strokeRings;
            arms = malletArms;
            radii = headRadii;
            down = new Quaternion[arms.Length];
            for (int i = 0; i < arms.Length; i++) down[i] = arms[i] != null ? arms[i].localRotation : Quaternion.identity;
            Raised = new float[arms.Length];
            hall = transform.parent;
        }

        // How far up the mallet is `since` seconds after a stroke.
        public static float RaiseAt(float since, float period)
        {
            float u = Mathf.Clamp01(since / Mathf.Max(.01f, period));
            if (u < Rebound) return Lift * Smooth(u / Rebound);
            if (u < 1f - Fall) return Mathf.Lerp(Lift, 1f, (u - Rebound) / (1f - Fall - Rebound));
            float k = (u - (1f - Fall)) / Fall;
            return 1f - k * k;
        }

        void LateUpdate()
        {
            if (pads == null || !BanquetShowKit.Watched(hall)) return;
            for (int d = 0; d < pads.Length; d++)
            {
                var pad = pads[d];
                if (pad == null || pad.Period <= 0f) continue;
                float period = pad.Period, since = period - pad.SecondsToFire;
                float raise = RaiseAt(since, period);
                Raised[d] = raise;
                if (d < arms.Length && arms[d] != null) arms[d].localRotation = down[d] * Quaternion.Euler(-Raise * raise, 0f, 0f);
                if (d < looks.Length && looks[d] != null)
                {
                    float give = Give * Mathf.Exp(-since / GiveSeconds);
                    looks[d].localScale = new Vector3(1f + give * .5f, 1f - give, 1f + give * .5f);
                }
                if (d < rings.Length && rings[d] != null)
                {
                    bool shown = since < RingSeconds;
                    if (rings[d].gameObject.activeSelf != shown) rings[d].gameObject.SetActive(shown);
                    if (shown)
                    {
                        float s = radii[d] * Mathf.Lerp(.15f, .95f, Mathf.Sqrt(since / RingSeconds));
                        rings[d].localScale = new Vector3(s, 1f, s);
                    }
                }
            }
        }

        static float Smooth(float x)
        {
            x = Mathf.Clamp01(x);
            return x * x * (3f - 2f * x);
        }
    }
}
