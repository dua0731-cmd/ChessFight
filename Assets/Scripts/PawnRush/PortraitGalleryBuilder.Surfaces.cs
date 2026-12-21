using System;
using ChessFight.Gameplay;
using UnityEngine;

namespace ChessFight.PawnRush
{
    // 12-19 (R1083, user "C 발소리 · 착지 · 오르기"; Docs/PawnRush/PAWN_RUSH_PORTRAIT_GALLERY_SFX.md section C): the
    // gallery's walking boards, ladders and wire racks marked for the shared course sounds.
    //   - every board a pawn walks on (C-1's table: the servants' stair and landing, the scaffold and the seesaw, the
    //     store's ramp and 14 m step, the beam's boards, the east upper floor, the louvers, the doorsteps' ledges, the box
    //     floors behind the pictures and the servants' way under the rooms) gets WoodFloor (the footsteps' wood) and a
    //     landing knock (C1, PgWoodLand0 - 2) - not the servants' way, where a chute's foot has its own (B38);
    //   - the three ladder kinds (C2, PgClimbLadder) and the wire racks, the climbing one and the closed ones (C3,
    //     PgClimbMesh), a climbing loop of their own.
    // The stone floors stay as they are (the dry steps); the 9 m of walnut boards drawn over the hall floor under the
    // servants' passage stay stone too (its collider is the hall floor's, section 6 item 5).
    public static partial class PortraitGalleryBuilder
    {
        const string SfxPath = "PortraitGallerySfx/";
        // the AudioSource volumes bake.py gives (ArtSource/PawnRush/PortraitGallery/Sound)
        const float WoodLandGain = 1f, LadderGain = .892f, MeshGain = 1f;

        static readonly string[] WoodNames =
        {
            "PG servants' stair", "PG stair nosing", "PG stair landing", "PG bridge doorstep E", "PG bridge doorstep E ledge",
            "PG bridge doorstep W", "PG bridge doorstep W ledge", "PG scaffold boards", "PG seesaw plank board",
            "PG store ramp", "PG store landing (14 m)", "PG beam doorstep W ledge", "PG beam doorstep E ledge",
            "PG east upper floor", "PG east upper ramp", "PG skylight doorstep E", "PG skylight doorstep E ledge",
            "PG skylight doorstep W ledge", "PG portrait box floor", "PG servants' way floor",
        };
        static readonly string[] WoodStarts = { "PG beam board ", "PG louver floor " };
        static readonly string[] LadderNames = { "PG stair ladder", "PG stair ladder lean", "PG upper ladder" };
        const string WayLadder = "PG servants' way ladder ", ChuteFoot = "PG servants' way floor";
        static readonly string[] MeshNames = { "PG rack mesh", "PG climbing rack mesh" };

        static void Surfaces(Transform content)
        {
            int wood = 0, ladders = 0, meshes = 0;
            foreach (var c in content.GetComponentsInChildren<Collider>(true))
            {
                string n = c.name;
                if (Array.IndexOf(WoodNames, n) >= 0 || StartsWithAny(n, WoodStarts))
                {
                    if (c.GetComponent<WoodFloor>() == null) c.gameObject.AddComponent<WoodFloor>();
                    if (n != ChuteFoot)
                    {
                        var s = Mark(c);
                        s.land = SfxPath + "PgWoodLand";
                        s.landTakes = 3;
                        s.landGain = WoodLandGain;
                    }
                    wood++;
                }
                else if (Array.IndexOf(LadderNames, n) >= 0 || n.StartsWith(WayLadder, StringComparison.Ordinal))
                {
                    var s = Mark(c);
                    s.climb = SfxPath + "PgClimbLadder";
                    s.climbGain = LadderGain;
                    ladders++;
                }
                else if (Array.IndexOf(MeshNames, n) >= 0)
                {
                    var s = Mark(c);
                    s.climb = SfxPath + "PgClimbMesh";
                    s.climbGain = MeshGain;
                    meshes++;
                }
            }
            if (Application.isPlaying) Debug.Log($"[초상화 회랑] 소리 바닥 · 벽: 나무 바닥 {wood} · 사다리 {ladders} · 철망 {meshes}");
        }

        static CourseSurfaceSound Mark(Collider c)
        {
            var s = c.GetComponent<CourseSurfaceSound>();
            return s != null ? s : c.gameObject.AddComponent<CourseSurfaceSound>();
        }

        static bool StartsWithAny(string n, string[] starts)
        {
            foreach (var s in starts)
                if (n.StartsWith(s, StringComparison.Ordinal)) return true;
            return false;
        }
    }
}
