using UnityEngine;
#if CF_URP
using UnityEngine.Rendering.Universal;
#endif

namespace ChessFight.PawnRush
{
    // The box a way chevron's decal is projected in (2026-12-22), shared by every map's *WayDecals: on the floor only. A URP
    // decal paints whatever surface lies inside its box; at 1.2 m deep, centred on the floor, the gold also lay on the pawns
    // and the animals standing on a chevron, up to 0.6 m high.
    //  - The box ends Above over the line it lies on (the lines run about 0.03 m over the floor) and reaches Below under it,
    //    where a floor a little lower than its line still takes the chevron.
    //  - On a slope or a stair the box lies along the slope instead of level, or it would need the slope's rise over the
    //    chevron's length on top. A stair's treads stand half a step out of that plane: `step` is added for them.
    //  - Not decal layers (URP's "Use Rendering Layers"): they make every opaque shader of the whole game write a second
    //    target (with MSAA, a prepass of the whole scene), and every floor of every map would have to carry a layer of its
    //    own. Many of the project's own shaders do not write it, and their floors would lose the chevrons.
    // Tools/Run-WayDecals.ps1 measures it on every map: the chevron still whole on the floor, none of it on a body.
    public static class WayDecalBox
    {
        public const float Above = .04f, Below = .3f;   // m over / under the way's line
        public const float StairStep = .2f;             // m: a stair's riser, where the caller gives none

        /// <summary>The projector's turn on a way going along <paramref name="dir"/>: down onto the surface walked, the
        /// chevron's point (+y) along the way.</summary>
        public static Quaternion Turn(Vector3 dir)
        {
            Vector3 flat = Vector3.ProjectOnPlane(dir, Vector3.up);
            if (flat.sqrMagnitude < 1e-6f) return Quaternion.LookRotation(Vector3.down, Vector3.forward);
            Vector3 normal = Vector3.Cross(dir, Vector3.Cross(Vector3.up, flat)).normalized;
            return Quaternion.LookRotation(-normal, dir.normalized);
        }

#if CF_URP
        /// <summary>The projector's box and angle fade for a mark of <paramref name="size"/> (m across, m along) on a way
        /// going along <paramref name="dir"/>; <paramref name="step"/> is the height of the steps, if it climbs.</summary>
        public static void Fit(DecalProjector p, Vector2 size, Vector3 dir, float step = StairStep)
        {
            float pitch = Mathf.Asin(Mathf.Clamp01(Mathf.Abs(dir.normalized.y))) * Mathf.Rad2Deg;
            // all of it from 2 degrees on: a slope of a degree over a sill is no stair, and a foot stands in what it adds
            float above = Above + step * .5f * Mathf.InverseLerp(1f, 2f, pitch);
            p.size = new Vector3(size.x, size.y, above + Below);
            p.pivot = new Vector3(0f, 0f, (Below - above) * .5f);   // z runs down, into the floor
            // A face turned from the projector (a step's riser) lets the chevron go. On a stair the treads are turned from it
            // by the pitch and the risers by the rest of 90 degrees, so the fade has to end before those.
            p.endAngleFade = Mathf.Min(70f, 87f - pitch);
            p.startAngleFade = Mathf.Min(45f, Mathf.Max(pitch + 3f, p.endAngleFade - 10f));
        }
#endif
    }
}
