namespace ChessFight.PawnRush
{
    // pg-shell's G8 long walls (pg-top's before 12-12), the hall's shell (2026-12-12, ArtSource/PawnRush/PortraitGalleryModels/PLAN.md), from pg_g8_export.py.
    // Compared part by part with its PG_A01 / PG_A02 / PG_A03 sheet cell and confirmed by the user.
    public sealed partial class PortraitGalleryDressing
    {
        // The sandstone pilasters (A01b, v24) on the hall's side walls, wherever the wall runs solid from the floor to
        // the ceiling and nothing of the course stands within 0.8 m of it: 5 on the east wall, 8 on the west, in section
        // coordinates on Content. Pictures only: they cover nothing and add no collider.
        static readonly Hang[] ShellG8 =
        {
            new Hang { zone = "G8", model = "pg_g8_pilasters" },
            // The long walls (v4, 12-13): pg-floor's confirmed G0 wall sweep (red cloth, walnut wainscot, cream cornice
            // 23.2 - 24 m) along both side walls, 10 cm in front of the grey faces (the bay's panels sit 6.8 cm behind its
            // cloth), the openings cut and framed in sandstone, mitred round the south corners onto the foyer's wall. The
            // grey walls keep drawing behind it (G2 / G4 keep their wall blocks); the east upper floor's face, z 108 - 131,
            // stays pg-air's plaster. Pictures only.
            new Hang { zone = "G8", model = "pg_g8_walls" },
            // R1083 12-15 (the user, from a free camera outside: the outer walls were the grey box's navy, the north end
            // looked cut open): the building's outside skin, cream ashlar on every outward face of the grey shell, 3 cm
            // out and facing out (pg_g0_outside.py) - culled from inside, so the rooms look as before. Pictures only.
            new Hang { zone = "g0", model = "pg_outside" },
        };
    }
}
