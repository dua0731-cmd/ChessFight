using ChessFight.Gameplay;
using UnityEngine;

namespace ChessFight.PawnRush
{
    // A horse standing in its stall in the Royal Carriage Yard's mews (R1175), looking out over the half door: YardHorse
    // standing still - it breathes, swishes its tail and tosses its head a little (YardHorse.Pose) - on ObstacleClock. A picture:
    // no collider, and posed only while the camera is near enough to see it move.
    public sealed class MewsHorse : MonoBehaviour
    {
        const float Near = 45f;

        [SerializeField] YardHorse.Coat coat;
        [SerializeField] int seed;
        YardHorse horse;

        // Before the object is switched on.
        public void Configure(YardHorse.Coat coat, int seed)
        {
            this.coat = coat;
            this.seed = seed;
            // The built horse stands with its middle on this object, nose along +z.
            horse = YardHorse.Build(transform, new Vector3(0f, 0f, -.05f), coat, false, "Stalled horse");
        }

        void LateUpdate()
        {
            var eye = Camera.main;
            if (horse == null || eye == null || (eye.transform.position - transform.position).sqrMagnitude > Near * Near) return;
            horse.Pose(ObstacleClock.Now + seed * 3.7, 0f, 0f, 1f, 0f);
        }
    }
}
