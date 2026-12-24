using System.Collections.Generic;
using ChessFight.Game;
using UnityEngine;

namespace ChessFight.PawnRush
{
    // The land round the rook rampart (R1153, 2026-12-25): concept A's rock with the river in its gorge, meadows and hills out to
    // the haze (ArtSource/PawnRush/RookRampartModels/join/land.py). The grey box had only the castle's own ground, so from its walls
    // one looked into the sky's grey lower half. Pictures only: no collider, whoever leaves the castle's ground falls as before.
    //
    // It is far wider than the section, and the round's other sections lie on it. So it is drawn only while the camera is at the
    // castle; beyond the last building's door it is gone, and every other place looks as it did.
    [DefaultExecutionOrder(10010)]   // after whatever moves the camera (OrbitCamera 150, PawnRushIntroFly 10000)
    public sealed class RookRampartLand : MonoBehaviour
    {
        // Where it is drawn from, in the section's frame: x and z round the castle, z up to the end of the way behind its last door
        // (SectionCorridor.Length), where the next section begins.
        const float West = -260f, East = 260f, South = -260f, North = RookRampartBuilder.KeepZ + SectionCorridor.Length;

        Renderer[] parts;
        bool shown = true;

        /// <summary>Is the land drawn now (the checks look at it).</summary>
        public bool Shown => shown;
        public int Parts => parts != null ? parts.Length : 0;

        public static void AddTo(GameObject content, List<Renderer> land)
        {
            if (land.Count == 0 || content.GetComponent<RookRampartLand>() != null) return;
            content.AddComponent<RookRampartLand>().parts = land.ToArray();
        }

        /// <summary>Whether whoever stands at this point of the section's frame sees the land.</summary>
        public static bool SeenFrom(Vector3 at) => at.x > West && at.x < East && at.z > South && at.z < North;

        void LateUpdate()
        {
            var view = ZoneLight.View();
            if (view == null) return;
            bool on = SeenFrom(transform.InverseTransformPoint(view.transform.position));
            if (on == shown) return;
            shown = on;
            foreach (var part in parts)
                if (part != null) part.forceRenderingOff = !on;
        }
    }
}
