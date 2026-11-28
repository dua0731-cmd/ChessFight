using ChessFight.Gameplay;
using ChessFight.Network;
using UnityEngine;

namespace ChessFight.PawnRush
{
    // The ink bars that show a royal vault belt running (R725; R927 spec v3 2.8-2.9 and spec v5 3.3): a look only, no collider.
    // Slat k sits at start + Wrap(BeltTravel(belt, now) + k pitch, length) along the belt's axis in its parent's frame - +x for
    // the bridge's belt, +z for the strip's and the low path's (R725's, the default) - so the bars move with the belt's carry
    // on the obstacle clock, the same on every PC, and the one leaving the belt's end comes back in at its start. The slats
    // are children of Content (the section's frame), not of the scaled belt box; only their coordinate along the axis is set,
    // the others stay where the builder put them (the vault's slats are holders that carry an emerald beside the ink bar).
    public sealed class VaultSlats : MonoBehaviour
    {
        int belt;
        Transform[] slats;
        float start, length, pitch;
        Vector3 axis = Vector3.forward;

        public int Belt => belt;
        // The belt's axis in the slats' parent's frame.
        public Vector3 Axis => axis;

        // belt: RoyalVaultRules.BeltBridge, BeltStrip or BeltLow. start and length: the run the slats loop over along +z, in
        // their parent's frame; pitch: the spacing.
        public void Configure(int belt, Transform[] slats, float start, float length, float pitch) =>
            Configure(belt, slats, start, length, pitch, Vector3.forward);

        // The same along `localAxis` (an axis of the parent's frame: the bridge's belt runs along +x).
        public void Configure(int belt, Transform[] slats, float start, float length, float pitch, Vector3 localAxis)
        {
            this.belt = belt;
            this.slats = slats;
            this.start = start;
            this.length = length;
            this.pitch = pitch;
            axis = localAxis.sqrMagnitude > 1e-12f ? localAxis.normalized : Vector3.forward;
            Apply(ObstacleClock.Now);
        }

        void Update() => Apply(ObstacleClock.Now);

        // Puts every slat where the belt has carried it at a clock time (in double: the travel is clock-sized).
        public void Apply(double time)
        {
            if (slats == null || length <= 0f) return;
            double travel = RoyalVaultRules.BeltTravel(belt, time);
            for (int k = 0; k < slats.Length; k++)
            {
                var slat = slats[k];
                if (slat == null) continue;
                var p = slat.localPosition;
                float along = start + (float)RoyalVaultRules.Wrap(travel + k * (double)pitch, length);
                slat.localPosition = p + axis * (along - Vector3.Dot(p, axis));
            }
        }
    }
}
