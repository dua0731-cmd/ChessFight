using ChessFight.Gameplay;
using UnityEngine;

namespace ChessFight.RagdollLab
{
    // R1155 (12-27): the hands and the floor (asked by PawnHand). Checked by LabAutoTest.OwnFloor.
    public partial class RagdollPawn
    {
        /// <summary>
        /// This place is on the floor that it is on itself, or on a step that it could walk up: nothing to hold on to. One that got up with the grab
        /// key down took hold of the floor, and lay there for as long as the key was held (ten times in the four matches of 12-26); and one that was
        /// dragged along the floor stopped the captor dead with it. An edge that it hangs from is no floor of its own: there is none under it.
        /// Nor is a thing to take hold of that lies there (a rope's knot: GrabOnlySurface).
        /// </summary>
        internal bool OwnFloor(Collider c, Vector3 at, Vector3 hand)
        {
            if (PoseOverride != null || !groundFound) return false;
            Vector3 off = hand - at, below = new Vector3(bodies[0].position.x, groundY, bodies[0].position.z);
            return off.y >= FloorFacesUp * off.magnitude && Vector3.Dot(at - below, groundNormal) < FloorHigh && (c == groundCollider || !GrabOnlySurface.Marks(c));
        }

        const float FloorFacesUp = 0.6f, FloorHigh = 0.3f;   // the y of the way that it faces: steeper is a wall to climb; m
    }
}
