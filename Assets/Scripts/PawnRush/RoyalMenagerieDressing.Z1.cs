using System;
using UnityEngine;
using T = ChessFight.PawnRush.RoyalMenagerieTimes;

namespace ChessFight.PawnRush
{
    // Zone 1, the tigers' meat lines (R1121 map production step 6, 2026-12-21: the user "확정, 유니티에 걸어" after the
    // meat lump; ArtSource/PawnRush/RoyalMenagerieModels/rm_z1_tigers.py, sheet RM_A03). Three models:
    //   RM_Z1_Lines   - the section's frame: every line's rope in its sandy groove and the candy-striped rope post by the
    //                   rail; covers the builder's half-metre rope and groove strips and the post box.
    //   RM_Z1_PitRail - the section's frame: cream rails and balusters along every "RM pit rail" run, a striped post with a
    //                   gold ball at every second bar; covers the "RM pit rail (bars)" groups (pictures only; the unseen
    //                   colliders stay).
    //   RM_Z1_Meat    - a lump's own frame (origin = the ball's middle, the bone along +x): on a stand inside every
    //                   "RM meat <k>" ball, so it moves and hides with it; the stand turns the bone up the line, toward the
    //                   winch, from the ball's own motion (MeatLumpFacing) - a picture of the clock-driven ball, nothing to
    //                   send online.
    public sealed partial class RoyalMenagerieDressing
    {
        static readonly Hang[] TigerZone =
        {
            new Hang { zone = "Z1", model = "RM_Z1_Lines", on = null, under = "RM ① tigers on the meat lines",
                       covers = new[] { "RM meat line's rope", "RM meat line's groove", "RM meat line's post" } },
            new Hang { zone = "Z1", model = "RM_Z1_PitRail", on = null, under = null,
                       covers = new[] { "RM pit rail (bars)" } },
        };

        static readonly Action<RoyalMenagerieDressing> TigerZoneMeat = d =>
        {
            var lump = Load("Z1", "RM_Z1_Meat");
            if (lump == null) return;
            for (int k = 0; k < T.LineB.Length; k++)
            {
                var meats = d.FindAll("RM meat " + k);
                var wheels = d.FindAll("RM winch wheel " + k);
                if (meats.Count == 0) continue;
                var meat = meats[0];
                var stand = d.Stand(meat, "RM meat stand " + k, Vector3.zero, Quaternion.identity);
                var facing = stand.gameObject.AddComponent<MeatLumpFacing>();
                facing.winch = wheels.Count > 0 ? wheels[0] : null;
                if (d.HangOn(stand, lump) != null) d.Models++;
                Cover(meat, "RM meat " + k, d.Covered);
            }
        };

        // Turns a meat lump's model along its line: the bone (model +x) up the way the ball last moved, toward the winch;
        // before it first moves, level toward the winch. After the tiger has moved the ball, before the rope (.Z1Rope.cs)
        // reads the lump's ties.
        [DefaultExecutionOrder(100)]
        public sealed class MeatLumpFacing : MonoBehaviour
        {
            public Transform winch;
            const float TurnMost = 240f;     // deg/s: eased to a new way (12-22: it turned 28.6 deg in one frame as the wiggle let it down)
            Vector3 last;
            bool started, settled;           // it has moved (or been level) once; it is turned the way it lies
            Quaternion aim = Quaternion.identity;

            // Before the lump first shows (12-22: its tiger was already eating as the map began): turned level toward the
            // winch as if at p, so the copy the tiger puts down lies as the lump will - it turned 148 deg in one frame.
            public void Settle(Vector3 p)
            {
                if (started || winch == null) return;
                Vector3 d = winch.position - p;
                d.y = 0f;
                if (d.sqrMagnitude <= 1e-6f) return;
                transform.rotation = aim = Quaternion.LookRotation(d.normalized, Vector3.up) * Quaternion.Euler(0f, -90f, 0f);
                settled = true;
            }

            void LateUpdate()
            {
                Vector3 p = transform.parent != null ? transform.parent.position : transform.position;
                Vector3 up = winch != null ? winch.position - p : Vector3.forward;
                Vector3 d;
                if (started && (p - last).sqrMagnitude > 1e-6f) d = p - last;
                else if (!started) { d = up; d.y = 0f; }
                else d = Vector3.zero;       // not moved: on toward the way it last took
                if (d != Vector3.zero) last = p;
                started = true;
                if (Vector3.Dot(d, up) < 0f) d = -d;
                if (d.sqrMagnitude > 1e-8f) aim = Quaternion.LookRotation(d.normalized, Vector3.up) * Quaternion.Euler(0f, -90f, 0f);
                transform.rotation = settled && Application.isPlaying ? Quaternion.RotateTowards(transform.rotation, aim, TurnMost * Time.deltaTime) : aim;
                settled = true;
            }
        }
    }
}
