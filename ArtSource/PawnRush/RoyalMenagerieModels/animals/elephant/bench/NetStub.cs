using UnityEngine;

namespace ChessFight.PawnRush
{
    // The bench has no host and no other PC (RoyalMenagerieNet.Elephants.cs, 12-26): never led, nothing to slide off.
    public sealed partial class HuntingElephant
    {
        struct NoSlip { public Vector3 At(double t) => Vector3.zero; }
        NoSlip slip, slipYaw;
        bool led;
        static float Wrapped(float d) => Mathf.Repeat(d + 180f, 360f) - 180f;
        void Listen(double now, float dt) { }
        void Trail(double now, float u, float dt) { }
    }
}
