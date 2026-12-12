namespace ChessFight.PawnRush
{
    // pg-top's G8, the hall's shell (2026-12-12, ArtSource/PawnRush/PortraitGalleryModels/PLAN.md), from pg_g8_export.py.
    // Compared part by part with its PG_A01 / PG_A02 / PG_A03 sheet cell and confirmed by the user.
    public sealed partial class PortraitGalleryDressing
    {
        // The sandstone pilasters (A01b, v24) on the hall's side walls, wherever the wall runs solid from the floor to
        // the ceiling and nothing of the course stands within 0.8 m of it: 5 on the east wall, 8 on the west, in section
        // coordinates on Content. Pictures only: they cover nothing and add no collider.
        static readonly Hang[] ShellG8 =
        {
            new Hang { zone = "G8", model = "pg_g8_pilasters" },
        };
    }
}
