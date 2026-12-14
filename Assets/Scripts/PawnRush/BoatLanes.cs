using ChessFight.Network;
using UnityEngine;

namespace ChessFight.PawnRush
{
    // The royal water garden's boat lanes (v31 beat 6): four lanes across the reservoir, two boats each. When the
    // round is set (ISectionPart), the section's seed picks every lane's way and speed (RoyalWaterGardenRules.
    // RollBoatLanes: R1025 neighbouring lanes opposite ways, 2.0 / 2.5 / 3.0 m/s) and the boats take them. The same seed gives
    // every PC the same lanes, and each boat's place is a function of its lane and the shared clock: nothing is sent.
    // R1056: when the section's easy way opens they row together into a pontoon instead (Moor).
    public sealed class BoatLanes : MonoBehaviour, ISectionPart
    {
        [SerializeField] GardenBoat[] boats = new GardenBoat[0];
        [Tooltip("The lane (0 = south) of each boat above.")]
        [SerializeField] int[] laneOf = new int[0];

        RoyalWaterGardenRules.BoatLane[] lanes;

        public RoyalWaterGardenRules.BoatLane[] Lanes => lanes;

        // For the builder: on an inactive object, before Awake.
        public void Configure(GardenBoat[] boats, int[] laneOf)
        {
            this.boats = boats;
            this.laneOf = laneOf;
        }

        // R1056: the easy way opens - every boat rows to the pontoon (GardenBoat.Moor, RoyalWaterGardenRules.MoorPath).
        // Returns each lane's boat on the pontoon's line (null if a lane has none here), south lane first.
        public GardenBoat[] Moor()
        {
            var line = new GardenBoat[RoyalWaterGardenRules.Lanes];
            for (int i = 0; i < boats.Length && i < laneOf.Length; i++)
            {
                var boat = boats[i];
                if (boat == null || laneOf[i] < 0 || laneOf[i] >= line.Length) continue;
                boat.Moor();
                if (boat.OnLine) line[laneOf[i]] = boat;
            }
            return line;
        }

        public void OnSection(PawnRushSection section)
        {
            lanes = RoyalWaterGardenRules.RollBoatLanes(section.Seed);
            for (int i = 0; i < boats.Length && i < laneOf.Length; i++)
                if (boats[i] != null && laneOf[i] >= 0 && laneOf[i] < lanes.Length) boats[i].SetLane(lanes[laneOf[i]]);
        }
    }
}
