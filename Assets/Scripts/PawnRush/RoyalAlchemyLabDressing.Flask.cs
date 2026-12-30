using System;
using ChessFight.Gameplay;
using UnityEngine;

namespace ChessFight.PawnRush
{
    // The receiving flask under the way out's floor and the beam pump by the east pipe bridge (R1122, 2026-12-29; al_flask.py). The pump stands
    // where its own thick frame clears the walk (its pivot 5.2 m back along the bridge from the worm, 2.2 m to the side); it nods as CoolingWorm turned the grey
    // beam, the rod on its thin end only goes up and down. All pictures, as the grey ones were.
    public sealed partial class RoyalAlchemyLabDressing
    {
        static readonly Hang[] Flask =
        {
            new Hang { zone = "Flask", model = "AL_Flask", off = new[] { "AL beam pump post", "AL beam pump bracket", "AL beam pump beam" } },
        };

        static readonly Action<RoyalAlchemyLabDressing> FlaskMoves = d =>
        {
            if (!d.Models.Exists(m => m.name == "AL_Flask (model)")) return;
            Vector2 e = RoyalAlchemyLabBuilder.EastDir;
            foreach (var pivot in d.All("AL beam pump pivot"))
            {
                pivot.localPosition = RoyalAlchemyLabBuilder.WormFoot - new Vector3(e.x, 0f, e.y) * 5.2f + new Vector3(-e.y, 0f, e.x) * 2.2f + Vector3.up * 3.2f;
                d.HangOn(pivot.Find("AL beam pump rocker"), "Flask", "AL_PumpRocker");
                var rod = new GameObject("AL beam pump rod").transform;
                rod.SetParent(pivot, false);
                d.HangOn(rod, "Flask", "AL_PumpRod");
                rod.gameObject.AddComponent<AlchemyPumpRod>();
            }
        };
    }

    public sealed class AlchemyPumpRod : MonoBehaviour, IAlchemyPicture
    {
        const float Arm = 2.4f;

        // The beam's angle, CoolingWorm.PosePicture's.
        public static float Beam(double time)
        {
            double p = RoyalAlchemyLabTimes.Mod(time, RoyalAlchemyLabTimes.PumpCycle), down = RoyalAlchemyLabTimes.PumpCycle - RoyalAlchemyLabTimes.BeamDown;
            float k = p >= down ? (float)((p - down) / RoyalAlchemyLabTimes.BeamDown) : p < .4 ? 1f - (float)(p / .4) : 0f;
            return Mathf.Lerp(12f, -14f, k);
        }

        void Update() => PosePicture(ObstacleClock.Now);

        public void PosePicture(double time)
        {
            float a = Beam(time) * Mathf.Deg2Rad;
            transform.localPosition = new Vector3(-Arm * Mathf.Cos(a), -Arm * Mathf.Sin(a), 0f);
        }
    }
}
