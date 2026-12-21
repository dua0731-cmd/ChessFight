using UnityEngine;

namespace ChessFight.Gameplay
{
    // A character a device carries along a way the device sets (R1126, the King's cabinet's pneumatic tubes: the pawn
    // rides inside the glass tube instead of being thrown at its end). Every physics step the device names where the
    // character's hips should be and how fast that point moves; the whole body is carried there (gravity taken out,
    // the limbs keeping their own swing). A step nobody asks for ends the carry by itself; EndCarry ends it at once with
    // every part set to the given velocity. It lets go of whatever it held when the carry starts. Only the machine that
    // simulates the character calls it; a network puppet ignores it. Look it up next to the driver
    // (GetComponentInParent<ICarriable>()), as ILaunchable.
    public interface ICarriable
    {
        // The hips' point (the body the carry steers).
        Vector3 HipsPosition { get; }

        void CarryTo(Vector3 hips, Vector3 velocity, float gain);

        void EndCarry(Vector3 velocity);
    }
}
