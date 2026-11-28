using ChessFight.Gameplay;
using ChessFight.Network;
using UnityEngine;

namespace ChessFight.PawnRush
{
    // The top of one of the royal vault's backward emerald belts (V06', R725; R927 spec v3 2.8-2.9 and spec v5 3.3), on the
    // belt's static box like ConveyorBeltSurface: the box does not move, but says it does (IMovingSurface), so a pawn standing
    // on it is carried at the belt's speed along its axis (the ragdoll adds the surface's velocity under its feet). The speed
    // is RoyalVaultRules.BeltSpeed on the obstacle clock, counted along `axis` in this object's frame - the bridge's belt
    // (BeltBridge) along +x, the strip's (BeltStrip) and the low path's (BeltLow) along +z, R725's belts along +z, the
    // default - so the box stays axis-aligned like every other floor and every PC carries its riders alike. No state, nothing
    // kinematic.
    //
    // Unlike ConveyorBeltSurface (R685) it answers for any point, not only over the top: the bridge's sides are railed and its
    // ends are J1's and the court's edges; the low path's lies between the hall wall and its rail, its ends the forecourt's and
    // the still floor's edges; the strip's sides are its leaves' hinges, bared only while a leaf is lifted, when only riders
    // sliding over the hinge onto the belt meet them - and at these speeds (1.0..1.2 m/s, R518's 1.5 at most) touching a
    // belt's side does nothing harmful.
    public sealed class VaultBeltSurface : MonoBehaviour, IMovingSurface
    {
        [Tooltip("RoyalVaultRules.BeltBridge (0), BeltStrip (1) or BeltLow (2): which RoyalVaultRules.BeltSpeed")]
        [SerializeField] int belt;
        [Tooltip("The way BeltSpeed counts forward, in this object's frame (+z by default)")]
        [SerializeField] Vector3 axis = Vector3.forward;

        public int Belt => belt;
        // The world direction BeltSpeed is counted along.
        public Vector3 Direction => transform.TransformDirection(axis).normalized;

        // R725's belts: along this object's +z.
        public void Configure(int belt) => Configure(belt, Vector3.forward);

        public void Configure(int belt, Vector3 localAxis)
        {
            this.belt = belt;
            axis = localAxis.sqrMagnitude > 1e-12f ? localAxis.normalized : Vector3.forward;
        }

        public Vector3 PointVelocity(Vector3 worldPoint) => Direction * (float)RoyalVaultRules.BeltSpeed(belt, ObstacleClock.Now);

        public Quaternion DeltaRotation => Quaternion.identity;
    }
}
