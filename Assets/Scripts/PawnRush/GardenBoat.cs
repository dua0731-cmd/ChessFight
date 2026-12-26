using ChessFight.Gameplay;
using ChessFight.Network;
using UnityEngine;

namespace ChessFight.PawnRush
{
    // A boat on the royal water garden's reservoir (v31 beat 6, the user: "팀 보트는 가로로 여러 개가 랜덤한 방향으로
    // 움직여서 플레이어가 다음 보트로 넘어가면서"): it runs along its lane at the lane's speed and way, goes out of
    // sight under the tunnel at the end, sinks there, comes round under the water and rises in the other tunnel
    // (RoyalWaterGardenRules.BoatX / BoatDrop). A pure function of the shared obstacle clock and its lane, which
    // BoatLanes gives it from the section's seed, so every PC has it in the same place. Whoever stands on its deck is
    // carried (an Obstacle is an IMovingSurface). Both teams ride the same boats.
    public sealed class GardenBoat : Obstacle
    {
        [Tooltip("Which of its lane's boats (0, 1): they run a spacing apart.")]
        [SerializeField] int boat;
        [Tooltip("Along the lane where the builder put it (so the prefab shows the boats spread out); 0 = the middle.")]
        [SerializeField] float authoredX;
        [Header("The lane (BoatLanes sets these from the section's seed)")]
        [SerializeField] int dir = 1;
        [SerializeField] double speed = 2.0;
        [SerializeField] double offset;

        // For the builder: on an inactive object, before Awake.
        public void Configure(int boat, float authoredX)
        {
            this.boat = boat;
            this.authoredX = authoredX;
            offset = authoredX + RoyalWaterGardenRules.Loop * .5 - boat * RoyalWaterGardenRules.Spacing;
        }

        public void SetLane(RoyalWaterGardenRules.BoatLane lane)
        {
            if (dir != lane.Dir || speed != lane.Speed || offset != lane.Offset) newLane = true;
            dir = lane.Dir;
            speed = lane.Speed;
            offset = lane.Offset;
        }

        // R1194: given another lane (the section is configured after its boats have woken), its first step there is a cut: it was
        // swept up to 5 m through whoever stood in the way, or put there with a warning (R1118) when it was farther.
        bool newLane;

        public float X => (float)Along(ObstacleClock.Now + phase);

        // R1056: the easy way's pontoon (RoyalWaterGardenRules.MoorPath) - from the moment the way opened the boat rows to
        // its place at the pontoon and lies there; `moored` from then on, on every PC from its own moment (a snapshot apart).
        RoyalWaterGardenRules.Moor moor;
        bool moored;

        public bool Moored => moored;
        // Whether it lies on the pontoon's line (the planks' boat) or alongside the one that does.
        public bool OnLine => moored && moor.To == RoyalWaterGardenRules.PontoonX;
        // The obstacle-clock time it lies still at its place (moored only).
        public double InPlaceAt => moor.From + moor.Seconds - phase;

        // The easy way opens: row to the pontoon from where it is now (BoatLanes.Moor). Once.
        public void Moor()
        {
            if (moored) return;
            moor = RoyalWaterGardenRules.MoorPath(Lane, boat, ObstacleClock.Now + phase);
            moored = true;
        }

        // Along its lane at an Evaluate time: its lane's loop, or once moored the way to its place (no wrap).
        double Along(double time) =>
            moored && time >= moor.From ? RoyalWaterGardenRules.MoorX(moor, time) : RoyalWaterGardenRules.BoatX(Lane, boat, time);

        // R729: where the boat is along its lane now as if it were afloat - with no dive under the tunnels. Its own
        // transform sinks up to DiveDepth (9.8 m) at either end of the lane, so a height read off it there is far below
        // the open water's (the relief bridge took its deck height from it: SectionRelief, 11-20 build test).
        // A boat that has not woken yet has no start pose: it is still where the builder put it, afloat.
        public Vector3 Afloat => awake ? StartPosition + StartRotation * new Vector3(X - authoredX, 0f, 0f) : transform.position;

        bool awake;

        protected override void Awake()
        {
            awake = true;
            base.Awake();
        }

        // R633: how fast it runs along its lane (world, m/s), from the lane itself rather than from where it was drawn
        // last frame. Online a client's obstacle clock holds and catches up between the host's snapshots, so the drawn
        // boat's step from frame to frame swung between none and double; the water's wake (its wavelength goes with the
        // speed squared) flickered with it.
        // R1056: once moored, how fast it rows to its place (none once there).
        public Vector3 LaneVelocity => StartRotation * new Vector3(moored ? (float)RoyalWaterGardenRules.MoorSpeed(moor, ObstacleClock.Now + phase) : (float)(dir * speed), 0f, 0f);

        RoyalWaterGardenRules.BoatLane Lane => new RoyalWaterGardenRules.BoatLane { Dir = dir, Speed = speed, Offset = offset };

        // R531: the wrap under the water is a cut (RoyalWaterGardenRules.BoatWraps): put there, not swept 48 m in one step.
        // The times are Evaluate's (the phase is in them).
        // R1056: a moored boat no longer wraps (only before the moment it was moored can it have).
        protected override bool JumpsBetween(double from, double to)
        {
            if (newLane) { newLane = false; return true; }
            if (moored && to >= moor.From) return from < moor.From && RoyalWaterGardenRules.BoatWraps(Lane, boat, from, moor.From);
            return RoyalWaterGardenRules.BoatWraps(Lane, boat, from, to);
        }

        protected override void Evaluate(double time, out Vector3 position, out Quaternion rotation)
        {
            double x = Along(time);
            float drop = (float)RoyalWaterGardenRules.BoatDrop(x);
            rotation = StartRotation;
            position = StartPosition + StartRotation * new Vector3((float)x - authoredX, -drop, 0f);
        }
    }
}
