using ChessFight.Gameplay;
using UnityEngine;

namespace ChessFight.RagdollLab
{
    /// <summary>
    /// R1123: carried through the air by a machine (IMachineCarry: the royal jewel workshop's lights and claws) - the outer
    /// flight the Sword Fight skills already use (Fly / EndFlight), so a light carries a pawn like a skill does, with no
    /// teleport. While carried the machine reads the player's move, sprint (spending stamina as a sprint on foot does) and
    /// left click.
    /// </summary>
    public partial class RagdollPawn : IMachineCarry
    {
        public bool Carry(Vector3 hips, Vector3 velocity, Vector3 facing, float lean)
        {
            if (NetworkPuppet) return false;
            Face(facing);
            Fly(hips, velocity, lean);
            return true;
        }

        public void Drop(Vector3 velocity) => EndFlight(velocity);

        public Vector3 CarryMove => input.move;

        public bool CarrySprint(float dt)
        {
            if (!input.sprint || Exhausted || stamina <= 0f) return false;
            UseStamina(P, P.sprintDrain * dt);
            return true;
        }

        public bool CarryShove => input.shove || input.shoveHeld;
    }
}
