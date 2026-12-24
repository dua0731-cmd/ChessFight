using ChessFight.Gameplay;
using UnityEngine;
using RC = ChessFight.Network.RoyalChapelRules;

namespace ChessFight.PawnRush
{
    // ② One of the chapel's three revolving doors (R1131; v8, 12-25: a door of the chapel's front, no longer a confessional): a round
    // booth split by a grid wall into two compartments, one open to the court and one to the porch. Water runs into the bowl over it, and
    // when that is full it pours out over a gilded wheel and the door makes half a turn, riding everybody on its floor (IMovingSurface):
    // whoever stood in the court's compartment comes out in the chapel, whoever dawdled in the other is carried back out. One of the
    // three at a time, on the shared clock and the round's seed (RoyalChapelRules.DrumAngle), so nothing is sent. Up to v7 whoever knelt
    // on a cushion in it set it off, and all three stood ready at any time.
    //   This object: the rotor (floor, grid wall, shell), a kinematic body under the drum's root - its middle on the terrace's height,
    //   +z the way on.
    public sealed class ChapelDrum : ChapelMover
    {
        [SerializeField] int door;
        [SerializeField] CameraSeeThroughToggle seeThrough;
        [SerializeField] Transform water;                    // in the bowl, scaled about the bowl's foot
        [SerializeField] Transform wheel;                    // turns about its own z
        [SerializeField] GameObject pour;                    // from the bowl onto the wheel

        // The follow camera looks through its shell so long before it turns.
        const double SeenThrough = .8;

        public int Door => door;

        public void Configure(ChapelRound seed, int which, CameraSeeThroughToggle toggle, Transform bowlful, Transform gilded, GameObject stream)
        {
            round = seed;
            door = which;
            seeThrough = toggle;
            water = bowlful;
            wheel = gilded;
            pour = stream;
        }

        protected override void Evaluate(double time, out Vector3 position, out Quaternion rotation)
        {
            var frame = transform.parent;
            var turn = Quaternion.Euler(0f, (float)RC.DrumAngle(time, Seed, door), 0f);
            position = frame != null ? frame.position : transform.position;
            rotation = frame != null ? frame.rotation * turn : turn;
        }

        void Update() => Show(ObstacleClock.Now);

        // What one sees of it besides the rotor at a clock time.
        public void Show(double now)
        {
            bool turns = RC.DrumTurns(now, Seed, door);
            if (seeThrough != null) seeThrough.Set(turns || RC.DrumUntil(now, Seed, door) < SeenThrough);
            if (water != null)
            {
                // The bowl is a paraboloid, so what stands in it is one too, smaller.
                float full = Mathf.Max(.002f, (float)RC.DrumFull(now, Seed, door)), wide = Mathf.Sqrt(full);
                water.localScale = new Vector3(wide, full, wide);
            }
            if (wheel != null) wheel.localRotation = Quaternion.Euler(0f, 0f, -2f * (float)RC.DrumAngle(now, Seed, door));
            bool pours = turns && RC.DrumSince(now, Seed, door) < RC.DrumTurnSeconds - .15;
            if (pour != null && pour.activeSelf != pours) pour.SetActive(pours);
        }
    }

    // A set of moving pictures and solids the follow camera looks through while their device moves (CameraSeeThrough,
    // switched on and off together).
    public sealed class CameraSeeThroughToggle : MonoBehaviour
    {
        [SerializeField] ChessFight.Game.CameraSeeThrough[] parts = new ChessFight.Game.CameraSeeThrough[0];
        bool on;

        public void Configure(ChessFight.Game.CameraSeeThrough[] seeThrough)
        {
            parts = seeThrough;
            on = true;
            Set(false);
        }

        public void Set(bool value)
        {
            if (on == value) return;
            on = value;
            foreach (var p in parts)
                if (p != null) p.enabled = value;
        }
    }
}
