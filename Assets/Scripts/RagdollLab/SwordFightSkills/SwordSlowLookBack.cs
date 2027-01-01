using UnityEngine;

namespace ChessFight.RagdollLab
{
    /// <summary>
    /// The other half of <see cref="SwordSlowLook"/>: before anything else of the next frame (the network's snapshots at -150, the swords'
    /// step at -60) what was drawn late is where it really is again. A script of its own for its place in the order.
    /// </summary>
    [DefaultExecutionOrder(-32000)]
    public sealed class SwordSlowLookBack : MonoBehaviour
    {
        internal SwordSlowLook Look;

        void FixedUpdate() { if (Look != null) Look.PutBack(); }
        void Update() { if (Look != null) Look.PutBack(); }
    }
}
