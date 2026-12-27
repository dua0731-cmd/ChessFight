using UnityEngine;

namespace ChessFight.BotPlay
{
    // How likely a dive at somebody is to put him on the floor, learnt from the bots' own dives at each other (R1152, 12-25): what
    // the one that threw itself saw at that moment, and whether the other one lay by it. A small net, eleven things in, eight
    // cells, a chance out. Trained and written here by Tools/BotBench/chance.py; nothing between the two marks by hand.
    public static class BotChance
    {
        const int Seen = 11, Cells = 8;

        // <chance.py>
        // (1995 dives of 92 matches, 55 % landed; in matches it had not learnt from it told those that would from the others 0.75: .5 not at all, 1 always)
        static readonly float[] In =
        {
            -0.0001f, -0.2531f, 0.2470f, 0.0055f, 0.7686f, 0.0000f, -0.8421f, 0.0000f,
            0.0002f, 0.6145f, -0.0647f, -0.0205f, 0.1139f, -0.0002f, 0.3689f, -0.0000f,
            -0.0001f, -0.4678f, -0.2149f, 0.0046f, 0.6135f, 0.0001f, -0.3435f, -0.0000f,
            -0.0001f, 0.6356f, -0.0612f, 0.0070f, -0.1715f, 0.0001f, -0.2017f, 0.0000f,
            -0.0001f, -0.0871f, 0.1798f, 0.0089f, -0.3865f, 0.0001f, -0.2235f, 0.0000f,
            -0.0001f, 1.3411f, 2.5779f, 0.0052f, 0.1590f, 0.0001f, 0.1376f, 0.0000f,
            0.0002f, -0.1573f, 0.0850f, -0.0163f, 0.0690f, -0.0001f, 0.5162f, -0.0000f,
            0.0000f, -0.1014f, -0.1290f, -0.0006f, -0.0098f, -0.0000f, 0.0282f, -0.0000f,
            0.0003f, -1.2325f, -0.6602f, -0.0198f, 0.4592f, -0.0002f, 0.3807f, -0.0001f,
            0.0001f, 0.0476f, 0.0839f, -0.0041f, -0.2157f, -0.0000f, 0.5659f, -0.0000f,
            0.0001f, 0.1194f, 0.3527f, -0.0081f, 0.2828f, -0.0001f, -0.3926f, -0.0000f,
        };
        static readonly float[] InAt =
        {
            -0.0227f, -0.8489f, -2.5668f, -0.0248f, 0.6547f, -0.0883f, 0.7385f, 0.7102f,
        };
        static readonly float[] Out =
        {
            -0.0005f, 1.7448f, -2.3523f, 0.0391f, -1.1146f, 0.0004f, -1.3182f, 0.0000f,
        };
        const float OutAt = -0.8697f;
        // </chance.py>

        static readonly float[] x = new float[Seen];

        // leap: with a jump first. air: the other one is off the floor. d: m to him. al, ac: his speed away from it and across, own:
        // its own towards him. up: m he is higher. vy: his way up. when: s till they meet. sees: how far (degrees) he looks away from
        // it. turn: how far it has to turn.
        public static float Of(bool leap, bool air, float d, float al, float ac, float own, float up, float vy, float when, float sees, float turn)
        {
            x[0] = leap ? 1f : 0f;
            x[1] = air ? 1f : 0f;
            x[2] = To(d, .3f, 6.5f);
            x[3] = To(al, -5f, 5f);
            x[4] = To(ac, 0f, 5f);
            x[5] = To(own, -4f, 5f);
            x[6] = To(up, -1.8f, 1.8f);
            x[7] = air ? To(vy, -6f, 6f) : 0f;
            x[8] = To(when, 0f, 1.4f);
            x[9] = To(sees, 0f, 180f);
            x[10] = To(turn, 0f, 120f);
            float sum = OutAt;
            for (int c = 0; c < Cells; c++)
            {
                float h = InAt[c];
                for (int i = 0; i < Seen; i++) h += x[i] * In[i * Cells + c];
                sum += Out[c] * (float)System.Math.Tanh(h);
            }
            return 1f / (1f + Mathf.Exp(-sum));
        }

        static float To(float v, float lo, float hi) => (Mathf.Clamp(v, lo, hi) - (lo + hi) * .5f) / ((hi - lo) * .5f);
    }
}
