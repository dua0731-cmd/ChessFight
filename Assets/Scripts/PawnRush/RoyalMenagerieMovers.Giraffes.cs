using System;
using ChessFight.Gameplay;
using UnityEngine;
using T = ChessFight.PawnRush.RoyalMenagerieTimes;

namespace ChessFight.PawnRush
{
    // ④ One bone's solid parts of a giraffe (R1121, 12-25: .Times.Giraffes): the neck's walked pieces, or the skull, the face,
    // the muzzle and the horns. This object stands at the bone's joint, turned as the lowered bone is (GirHeld: the pose it is
    // built in); the bone's own sums carry it, so whoever stands on the neck or on the head rides that bone.
    public sealed class GiraffePart : RampartMover
    {
        [SerializeField] int index, bone;

        public int Index => index;
        public int Bone => bone;

        public void Configure(int giraffe, int ridden)
        {
            index = giraffe;
            bone = ridden;
        }

        protected override void Local(double time, out Vector3 offset, out Quaternion turn)
        {
            var now = T.GirPoseAt(index, Same(time));
            var built = T.GirHeld;
            Quaternion back = Quaternion.Inverse(built.Turn[bone]);
            offset = back * (now.At[bone] - built.At[bone]);
            turn = back * now.Turn[bone];
        }

        // One physics step, one moment for all of a giraffe's parts (a match's clock may tick between two of them).
        static readonly double[] stepKey = { double.NaN, double.NaN }, stepTime = new double[2];

        double Same(double time)
        {
            if (!Time.inFixedTimeStep) return time;
            double key = Time.fixedTimeAsDouble;
            if (stepKey[index] == key && Math.Abs(stepTime[index] - time) < .02) return stepTime[index];
            stepKey[index] = key;
            stepTime[index] = time;
            return time;
        }
    }
}
