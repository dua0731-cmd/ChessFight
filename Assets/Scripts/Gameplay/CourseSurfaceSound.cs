using System;
using UnityEngine;

namespace ChessFight.Gameplay
{
    // 2026-12-19 (R1083, the portrait gallery's sound list section C, user "C 발소리 · 착지 · 오르기"): what a floor or a
    // wall sounds like under a pawn's landing and in its hands while climbing, for the course sounds every map shares.
    // Put on the collider (as WoodFloor, which keeps the footsteps). The files are the map's own, named here by their
    // Resources path, so a map adds a surface without the shared code knowing the map (another map may name the same
    // files: one take for one thing).
    //   land:  a landing on the feet ('톡', RagdollLab PawnRushSkillSfx's CourseLandLight) plays one of `land`0 ..
    //          `land`(landTakes - 1) instead, at landGain; a flop ('털썩') keeps its own and adds the board's knock under it.
    //   climb: the climbing loop (RagdollLab PawnRushClimbSfx) is this loop instead of the hands' taps on stone, at
    //          climbGain (the AudioSource volume the bake gives).
    //   step:  (R1097 12-20, the royal kitchen's drums - its list's C-1 BarrelFloor) a footstep on it (RagdollLab
    //          PawnRushStepSfx), walking or running, is one of `step`0 .. `step`(stepTakes - 1) at stepGain instead of the
    //          mark's (WoodFloor ...) or the dry step - so a map adds a floor's steps without a mark of its own.
    //   round: (R1123 12-26, the royal jewel workshop's brass plates, pictures on a marble floor) a round patch of this floor
    //          that sounds of another mark, one on an object of its own at the patch's middle.
    //   now:   (R1120 12-27, the royal ice pond's bridge, iced over and sanded by turns) a floor that changes: the map says
    //          which mark a world point of it has at this moment (null: this one).
    // Every PC finds the surface itself from the moment's place, so nothing more is sent.
    public sealed class CourseSurfaceSound : MonoBehaviour
    {
        public string land;
        public int landTakes = 1;
        public float landGain = 1f;
        // How much of `land` is heard under a body coming down flat ('털썩': a dive, a knock-down); 0: the shared '털썩' alone
        // (the royal ice pond, user 2026-12-27).
        public float flopGain = .7f;
        public string climb;
        public float climbGain = 1f;
        public string step;
        public int stepTakes = 1;
        public float stepGain = 1f;

        [NonSerialized] public Func<Vector3, CourseSurfaceSound> now;

        System.Collections.Generic.List<(CourseSurfaceSound mark, float radius)> rounds;

        public void Round(CourseSurfaceSound mark, float radius) =>
            (rounds ?? (rounds = new System.Collections.Generic.List<(CourseSurfaceSound, float)>())).Add((mark, radius));

        /// <summary>The mark at a world point of this floor: what it is there now, a round patch's there, else this one.</summary>
        public CourseSurfaceSound At(Vector3 point)
        {
            var changed = now?.Invoke(point);
            if (changed != null) return changed;
            if (rounds == null) return this;
            foreach (var (mark, radius) in rounds)
            {
                if (mark == null) continue;
                Vector3 d = point - mark.transform.position;
                if (d.x * d.x + d.z * d.z <= radius * radius) return mark;
            }
            return this;
        }

        static readonly RaycastHit[] hits = new RaycastHit[16];
        static readonly Collider[] near = new Collider[16];

        /// <summary>The mark of the nearest floor under `at` (from .5 m above it, `depth` below it), skipping `skip` (a
        /// pawn's own parts); null when that floor has none.</summary>
        public static CourseSurfaceSound Under(Vector3 at, float depth, Func<Collider, bool> skip)
        {
            int n = Physics.RaycastNonAlloc(at + Vector3.up * .5f, Vector3.down, hits, depth + .5f, ~0, QueryTriggerInteraction.Ignore);
            float best = float.MaxValue;
            Collider floor = null;
            Vector3 spot = at;
            for (int i = 0; i < n; i++)
            {
                var c = hits[i].collider;
                if (hits[i].distance >= best || (skip != null && skip(c))) continue;
                best = hits[i].distance;
                floor = c;
                spot = hits[i].point;
            }
            var under = floor != null ? floor.GetComponent<CourseSurfaceSound>() : null;
            return under != null ? under.At(spot) : null;
        }

        /// <summary>The marked wall with a climb sound nearest `at` within `reach`, or null.</summary>
        public static CourseSurfaceSound Held(Vector3 at, float reach)
        {
            int n = Physics.OverlapSphereNonAlloc(at, reach, near, ~0, QueryTriggerInteraction.Ignore);
            CourseSurfaceSound best = null;
            float closest = float.MaxValue;
            for (int i = 0; i < n; i++)
            {
                var s = near[i].GetComponent<CourseSurfaceSound>();
                if (s == null || string.IsNullOrEmpty(s.climb)) continue;
                float d = (near[i].bounds.ClosestPoint(at) - at).sqrMagnitude;
                if (d < closest) { closest = d; best = s; }
            }
            return best;
        }
    }
}
