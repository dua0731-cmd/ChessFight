using UnityEngine;

namespace ChessFight.PawnRush
{
    public static partial class MiniGamePalaceArt
    {
        // R1217: the wall over a corridor's exit. Four sections open higher than the corridor that leads into them, and from
        // inside they showed the sky between its roof and their own wall (dy, 12-28: one place at a time, nothing round it).
        // Each gets what its own hall would have there. Pictures only, in the last half metre of the corridor (its frame,
        // z 9.5 on): nearer to the section than the sky wall that hides the place behind (CourseVeil), which has to stay
        // behind them. No name here may start as a ceiling's does: CourseVeil measures the roof by those.
        public static void CorridorOverdoor(Transform root, PawnRushSection after, float height, CorridorKit kit)
        {
            if (after == null) return;
            if (after.GetComponent<ThroneHallSection>() != null) ThroneFanlight(Group(root, "Overdoor (throne hall)"), height);
            else if (after.GetComponent<WarRoomSection>() != null) WarRoomAttic(Group(root, "Overdoor (war room)"));
            else if (after.Id == RoyalLibrarySection.Id && kit != null) LibraryOverdoor(Group(root, "Overdoor (library)"), kit);
            else if (after.GetComponent<KingsCabinetSection>() != null) CabinetOverdoor(Group(root, "Overdoor (King's cabinet)"), height);
        }

        // The audience hall's door is 8 m to the springing of a round arch 12 m wide, the corridor's roof 7.8: a crimson
        // panel in the arch with a brass fan and a crown, as over the courts' doors.
        static void ThroneFanlight(Transform over, float height)
        {
            const float Springing = ThroneHallSection.DoorHeight, Radius = ThroneHallSection.DoorHalf;
            float slab = height + .3f;
            var red = M("BannerCrimson", "#8A2E2E", 0f, .95f);
            float bottom = slab - .05f, top = Springing + Radius + .3f;
            Box(over, "Overdoor panel", new Vector3(0f, (bottom + top) * .5f, 9.9f), new Vector3(2f * Radius + .5f, top - bottom, .16f), red);
            Box(over, "Overdoor cornice", new Vector3(0f, slab + .17f, 9.95f), new Vector3(2f * Radius - .04f, .34f, .34f), Stone);
            Box(over, "Overdoor cornice fillet", new Vector3(0f, slab + .37f, 9.95f), new Vector3(2f * Radius - .1f, .06f, .3f), Brass);
            var fan = Group(over, "Overdoor fan", new Vector3(0f, slab + .36f, 10f));
            const float Hub = 1.9f, Rim = 5.5f;
            FanArc(fan, Hub, 12, .12f, .1f);
            FanArc(fan, 3.7f, 14, .06f, .07f);
            FanArc(fan, Rim, 18, .14f, .12f);
            for (int i = 1; i < 12; i++)
            {
                var ray = Box(fan, "Overdoor ray", Quaternion.Euler(0f, 0f, i * 15f) * new Vector3((Hub + Rim) * .5f, 0f, 0f), new Vector3(Rim - Hub, .085f, .08f), Brass);
                ray.transform.localRotation = Quaternion.Euler(0f, 0f, i * 15f);
            }
            Crown(fan, new Vector3(0f, .42f, .02f), 1.4f);
        }

        // Half a ring over the fan's foot, in straight pieces.
        static void FanArc(Transform fan, float radius, int pieces, float width, float depth)
        {
            float step = 180f / pieces, chord = 2f * radius * Mathf.Sin(step * .5f * Mathf.Deg2Rad) + width * .15f;
            for (int i = 0; i < pieces; i++)
            {
                var turn = Quaternion.Euler(0f, 0f, (i + .5f) * step);
                var piece = Box(fan, "Overdoor arc", turn * new Vector3(radius * Mathf.Cos(step * .5f * Mathf.Deg2Rad), 0f, 0f), new Vector3(width, chord, depth), Brass);
                piece.transform.localRotation = turn;
            }
        }

        static Mesh attic;

        // The war room's south wall (the kit's EndWall) ends at 10.5 m, its vault springs at 12.3 and closes at 18: the same
        // sandstone on behind the wall's cornice, up into the vault.
        static void WarRoomAttic(Transform over)
        {
            var stone = KitMaterialFile("PR_Cor_SandStone");
            if (stone == null) return;
            if (attic == null)
            {
                const float Half = 15.2f, Low = 10.45f, High = 18.2f, Stones = 1f / 2.4f;    // the kit's own scale of the stones
                Vector3 room = Vector3.forward;
                attic = new Mesh
                {
                    name = "PR_MG_WarRoomAttic",
                    vertices = new[] { new Vector3(Half, Low), new Vector3(Half, High), new Vector3(-Half, High), new Vector3(-Half, Low) },
                    normals = new[] { room, room, room, room },
                    uv = new[] { new Vector2(-Half, Low) * Stones, new Vector2(-Half, High) * Stones, new Vector2(Half, High) * Stones, new Vector2(Half, Low) * Stones },
                    triangles = new[] { 0, 1, 2, 0, 2, 3 },
                };
                attic.RecalculateTangents();
                attic.RecalculateBounds();
            }
            var wall = new GameObject("Overdoor attic", typeof(MeshFilter), typeof(MeshRenderer));
            wall.transform.SetParent(over, false);
            wall.transform.localPosition = new Vector3(0f, 0f, 9.95f);
            wall.GetComponent<MeshFilter>().sharedMesh = attic;
            var picture = wall.GetComponent<MeshRenderer>();
            picture.sharedMaterial = stone;
            picture.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.TwoSided;
        }

        // The library's doorway is 10 m high, the kit's portal 8.5: the kit's own walnut header (10.5) behind the portal's
        // crown, and a board from its top to the doorway's.
        static void LibraryOverdoor(Transform over, CorridorKit kit)
        {
            int lights = MaxCorridorLights;
            HangKit(over, "Overdoor header", kit.Module("Header"), new Vector3(0f, kit.Data.ceiling_absolute ? 0f : kit.Data.height, 9.75f), true, 1f, kit, ref lights, 0);
            var dark = KitMaterialFile("PR_Cor_WalnutDark");
            Box(over, "Overdoor board", new Vector3(0f, 10.4f, 9.84f), new Vector3(13.2f, .2f, .3f), dark != null ? dark : Wood);
        }

        // The King's cabinet's vestibule is 9 m high and 7.2 wide, the gate frame before it 7.5 high.
        static void CabinetOverdoor(Transform over, float height)
        {
            const float Half = KingsCabinetHall.VestHalf + .8f, Top = KingsCabinetHall.DoorH;
            float low = height + 1f;
            Box(over, "Overdoor panel", new Vector3(0f, (low + Top + .2f) * .5f, 9.55f), new Vector3(2f * Half, Top + .2f - low, .1f), Cream);
            Box(over, "Overdoor board", new Vector3(0f, Top + .12f, 9.76f), new Vector3(2f * Half, .2f, .47f), Stone);
        }
    }
}
