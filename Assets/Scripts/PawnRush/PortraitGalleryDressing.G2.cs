using UnityEngine;

namespace ChessFight.PawnRush
{
    // G2, the revolving portrait door, the servants' stair and the keepers' eye holes (main chat, 2026-12-12,
    // ArtSource/PawnRush/PortraitGalleryModels/pg_g2_*.py, PLAN.md). Every part was compared with its PG_A06 / PG_A07 /
    // PG_C2 / PG_C3 sheet cell and confirmed by the user one by one. The two servants (setting caught pawns down,
    // pushing the door back) are one assembled figure (pg_g2_servant.py, the user 12-12: "아직 안나온 거 조립해서 유니티에
    // 넣어"), hung on each grey servant: hidden until the device shows it.
    //
    // Kept on purpose: the passage's two wall blocks (their gallery face is the G8 shell's; the passage's own plaster is
    // drawn 2 cm in front of their inner faces), the portrait eyes and eye holes (EyeHoles lights them).
    public sealed partial class PortraitGalleryDressing
    {
        static readonly Hang[] MainG2 =
        {
            // the door: the four wings and the hub turn with the rotor; the stone floor ring sits in the door's frame
            new Hang { zone = "g2", model = "pg_door_rotor", on = "PG door rotor", under = "PG door rotor",
                       covers = new[] { "PG door hub", "PG door wing*" } },
            new Hang { zone = "g2", model = "pg_door_floor", on = "PG revolving portrait door" },
            // the niche: pilasters, the arch, the drum's wall and ceiling, the bell (the grey bell's flashes are mirrored
            // on the model's, AfterG2)
            new Hang { zone = "g2", model = "pg_door_niche",
                       covers = new[] { "PG door drum wall", "PG door arch", "PG door lid", "PG door bell" } },
            // the servants' passage: timber and plaster walls, ceiling, stair, landing, the doorstep's boards and face
            new Hang { zone = "g2", model = "pg_passage",
                       covers = new[] { "PG east passage ceiling", "PG servants' stair", "PG stair nosing", "PG stair landing*",
                                        "PG bridge doorstep E*" } },
            // R1083 12-15: the door's opening through the wall, both reveals in the doors' cream blocks (pg_g2_reveals.py) -
            // the north one, open to the stair, showed the passage wall's grey end. Pictures only.
            new Hang { zone = "g2", model = "pg_g2_reveals" },
            new Hang { zone = "g2", model = "pg_ladder", covers = new[] { "PG stair ladder*" } },
            new Hang { zone = "g2", model = "pg_low_door" },
            // the five eye portraits (gallery fronts, passage backs) and their keepers on pedestals
            new Hang { zone = "g2", model = "pg_eye_portraits", under = "PG eye holes",
                       covers = new[] { "PG keeper's portrait", "PG keeper's portrait frame" } },
            new Hang { zone = "g2", model = "pg_keepers", under = "PG eye holes",
                       covers = new[] { "PG keeper's stepladder", "PG gallery keeper" } },
            // the servants: the grey figure's body and head go, the model rides it (shown and hidden with it)
            new Hang { zone = "g2", model = "pg_servant", on = "PG servant setting a caught pawn down",
                       under = "PG servant setting a caught pawn down", covers = new[] { "PG servant setting a caught pawn down *" } },
            new Hang { zone = "g2", model = "pg_servant", on = "PG servant pushing the door back",
                       under = "PG servant pushing the door back", covers = new[] { "PG servant pushing the door back *" } },
        };

        // Where each keeper's lantern hangs (pg_g2_keepers.py prints them), in the section's frame: the grey lamp ball
        // (its light is code's) goes inside it, smaller.
        static readonly Vector3[] KeeperLanterns =
        {
            new Vector3(9.20f, 1.85f, 52.10f), new Vector3(9.20f, 3.19f, 56.10f), new Vector3(9.20f, 4.52f, 60.10f),
            new Vector3(9.20f, 5.85f, 64.10f), new Vector3(9.20f, 8.22f, 69.80f),
        };

        static readonly System.Action<PortraitGalleryDressing> AfterG2 = d =>
        {
            var lamps = d.FindAll("PG keeper's lamp");
            for (int i = 0; i < lamps.Count && i < KeeperLanterns.Length; i++)
            {
                lamps[i].position = d.transform.TransformPoint(KeeperLanterns[i]);
                lamps[i].localScale *= .28f;
            }
            var greyBell = d.FindAll("PG door bell");
            var niche = ModelOn(d.transform, "pg_door_niche");
            var bell = niche != null ? FindChild(niche, "PG door bell model") : null;
            if (greyBell.Count > 0 && bell != null && greyBell[0].TryGetComponent<Renderer>(out var r))
                bell.gameObject.AddComponent<PortraitGalleryBellModel>().Set(r, bell.GetComponentsInChildren<Renderer>(true));
        };

        static Transform FindChild(Transform t, string name)
        {
            if (t.name == name) return t;
            for (int i = 0; i < t.childCount; i++)
            {
                var f = FindChild(t.GetChild(i), name);
                if (f != null) return f;
            }
            return null;
        }
    }

    // The dressed bell shows what the grey one shows: RevolvingDoor paints the grey bell's (hidden) renderer the warning
    // colour while it rings; the model is painted the same (no sway: the FBX child's pivot is the section's origin). A
    // picture only.
    public sealed class PortraitGalleryBellModel : MonoBehaviour
    {
        Renderer grey;
        Material calm;
        Renderer[] model = new Renderer[0];
        Material[][] own = new Material[0][];
        bool ringing;

        public void Set(Renderer greyBell, Renderer[] renderers)
        {
            grey = greyBell;
            calm = greyBell.sharedMaterial;
            model = renderers;
            own = new Material[renderers.Length][];
            for (int i = 0; i < renderers.Length; i++) own[i] = renderers[i].sharedMaterials;
        }

        void LateUpdate()
        {
            if (grey == null) return;
            var now = grey.sharedMaterial;
            bool ring = now != calm;
            if (ring != ringing)
            {
                ringing = ring;
                for (int i = 0; i < model.Length; i++)
                {
                    if (model[i] == null) continue;
                    if (ring)
                    {
                        var m = new Material[own[i].Length];
                        for (int k = 0; k < m.Length; k++) m[k] = now;
                        model[i].sharedMaterials = m;
                    }
                    else model[i].sharedMaterials = own[i];
                }
            }
        }
    }
}
