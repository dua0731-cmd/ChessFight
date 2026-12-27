using ChessFight.Gameplay;
using UnityEngine;
using B = ChessFight.PawnRush.RoyalJewelWorkshopBuilder;
using T = ChessFight.PawnRush.RoyalJewelWorkshopTimes;

namespace ChessFight.PawnRush
{
    // R1123 12-27, signs 6 and 7: the prisms' frames (B5, C38 - C40). Up to the frame the six branches sound alike (Light.cs;
    // the frames' floor too, A8): nothing here is heard until somebody stands in a wrong one. Its latch rattles, then quicker, for as long as it
    // still holds (B5, T.TipS; every PC sees who stands there, as RoyalJewelWorkshopFx does), it tips (C38) and its light goes out
    // at the ring it was ridden from (C39); a right one's lamp lights (C40). Which are tipped and lit is on every PC already.
    public sealed partial class RoyalJewelWorkshopSound
    {
        const float LatchRest = 1.2f, LatchAgain = .28f;
        readonly bool[] wasTipped = new bool[PrismFrames.Frames], wasLit = new bool[2];
        readonly float[] latchFrom = new float[PrismFrames.Frames], latchNext = new float[PrismFrames.Frames];
        float frameLookIn;
        bool framesKnown;

        void Frames(float dt)
        {
            if (prisms == null) return;
            frameLookIn -= dt;
            bool look = frameLookIn <= 0f;
            if (look) frameLookIn = .04f;
            Vector3 ear = SectionSoundGate.EarOr(frame.position);
            for (int k = 0; k < prisms.Count && k < wasTipped.Length; k++)
            {
                bool tipped = prisms.Tipped(k), tips = framesKnown && tipped && !wasTipped[k];
                wasTipped[k] = tipped;
                Vector3 floor = prisms.FrameFloor(k), way = prisms.Outward(k), at = frame.TransformPoint(floor);
                if (tips)
                {
                    Play("JwFrameTip", at, 3f, 28f);
                    prisms.Mouth(k, out Vector3 ring, out _, out _);
                    Play("JwLightDie", frame.TransformPoint(ring), 3f, 26f);
                }
                if (latchNext[k] > 0f && Time.time >= latchNext[k])
                {
                    latchNext[k] = 0f;
                    if (!tipped) Play("JwFrameLatch", at, 2f, 18f, 1f, 1.18f);
                }
                if (!look || tipped || Time.time < latchFrom[k] || prisms.RightOf(k / PrismFrames.PerPrism) == k % PrismFrames.PerPrism || (at - ear).sqrMagnitude > 20f * 20f) continue;
                if (WorkshopReach.Drivers(frame.TransformPoint(floor + Vector3.up * .5f), new Vector3(1.1f, .5f, .55f), frame.rotation * Quaternion.LookRotation(way)).Count == 0) continue;
                latchFrom[k] = Time.time + LatchRest;
                latchNext[k] = Time.time + LatchAgain;
                Play("JwFrameLatch", frame.TransformPoint(floor - way * B.CatchOut * .5f), 2f, 18f);
            }
            for (int p = 0; p < wasLit.Length; p++)
            {
                bool lit = prisms.Lit(p);
                if (framesKnown && lit && !wasLit[p]) Play("JwFrameLamp", frame.TransformPoint(prisms.FrameFloor(p * PrismFrames.PerPrism + prisms.RightOf(p)) + Vector3.up * 1.6f), 3f, 30f);
                wasLit[p] = lit;
            }
            framesKnown = true;
        }
    }
}
