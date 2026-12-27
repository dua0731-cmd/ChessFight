using ChessFight.Gameplay;
using UnityEngine;

namespace ChessFight.PawnRush
{
    // Turns a planet's pivot about its own (leaning) north axis; the pivot's parent is the orbit ring, which carries it round.
    // R1194: by the course's clock, not by this PC's frames: every PC sees the same side of it.
    public sealed class RoyalObservatoryPlanetSpin : MonoBehaviour
    {
        [SerializeField] float tilt, speed, start;

        public void Configure(float tiltDegrees, float degreesPerSecond, float startAngle)
        {
            tilt = tiltDegrees;
            speed = degreesPerSecond;
            start = startAngle;
            Update();
        }

        void Update()
        {
            float angle = (float)((start + ObstacleClock.Now * speed) % 360.0);
            transform.localRotation = Quaternion.AngleAxis(tilt, Vector3.right) * Quaternion.AngleAxis(angle, Vector3.up);
        }
    }
}
