using System;
using UnityEngine;
using R = ChessFight.Network.RoyalVaultRules;

namespace ChessFight.PawnRush
{
    // The guard treasure arches (R988 (3), the user 12-02 with a picture - a navy stone arch, dark inside, gold coins pouring
    // out of it with chests and rubies: "경비병 쪽에 있는 밑에 아치문으로 해서 시트랑 최대한 똑같이" ... "이 크기로", then
    // "아치문 Unity에 넣어", then "각 벽에 3개씩 해서 총 6개"). One door under each of the three guard bays on both walls,
    // centred between the bay's pilasters (section z 28.9, 42.35, 54.1) on the pit's floor; the first bay's is the size the
    // user chose, the narrower bays' the same door scaled (.93, .71) so the pilasters' bases keep 0.8 m clear of it:
    //   RvGuardArch   (Models/Hall, ArtSource/PawnRush/RoyalVaultModels/rv_guard_arch_model.py, exported by
    //                 rv_guard_arch_unity.py "arch") the navy stone jambs and voussoirs, the dark barrel-vaulted mouth 4.6 m
    //                 back through the wall, the coin heap pouring over the threshold 4.6 m into the pit, four chests,
    //                 rubies, gems and gold bars; two LOD levels. Its origin: the floor (CutY) under the middle of the
    //                 opening at the skirting's front (x -+12.4), its +X (Blender) into the pit.
    //                 Behind its stones a dark plate (every joint shows it, like mortar) and round the mouth behind the
    //                 wall a navy sleeve (the mouth reaches 4.6 m back, past the wall's outer face: seen from outside the
    //                 hall it is closed, not the hall seen through it).
    //   the hole      RvHall's skirting, gold rails and navy face are cut in the arch's outline, a little inside the outer
    //                 stones so no edge of it shows (rv_guard_arch_unity.py "hall"); the wall's outer face stays whole.
    //   the floor     RoyalVaultGoldFloor's mounds flatten over the heap's spill (Flatten), and the heap's coins (slot
    //                 coin_floor) glow with the floor's own material; the chessboard take leaves the door alone.
    //   the light     a warm glow inside the mouth and one low over the spill, each door (no shadows); the door casts its
    //                 own shadows two-sided, so the sun stays out of the mouth (the shell's are off).
    // Pictures only: no collider (the heap is under the pit's kill volume's floor KillY0 outside the wall), nothing
    // networked; every PC hangs its own.
    public sealed partial class RoyalVaultDressing
    {
        public const string GuardArchRoot = "RV guard arches";
        const string GuardArchModel = "RvGuardArch";

        // The doors (section frame): the origin on the floor (CutY: DressingTop - 1, written out - a static in another
        // partial file may not be set yet when this one is) at the skirting's front, the yaw that turns the model's
        // out-of-the-wall (+x) to face the pit, and its scale (rv_guard_arch_unity.py BAYS: the same numbers).
        const float GuardArchFloor = (float)R.DressingTop - 1f;
        static readonly (Vector3 at, float yaw, float scale)[] GuardArches =
        {
            (new Vector3(-12.4f, GuardArchFloor, 28.9f), 0f, 1f),
            (new Vector3(-12.4f, GuardArchFloor, 42.35f), 0f, .93f),
            (new Vector3(-12.4f, GuardArchFloor, 54.1f), 0f, .71f),
            (new Vector3(12.4f, GuardArchFloor, 28.9f), 180f, 1f),
            (new Vector3(12.4f, GuardArchFloor, 42.35f), 180f, .93f),
            (new Vector3(12.4f, GuardArchFloor, 54.1f), 180f, .71f),
        };

        // The heap's spill in front of a door (rv_guard_arch_model.py: SPILL 4.6 past FACE 0.3, fanning to about 3.3 + 2.9
        // either side) with a metre to spare, at the first door's scale: the coin floor's mounds go flat over it.
        const float SpillOut = 5.9f, SpillHalf = 7.2f, SpillBlend = 2f;

        // Near and far: the far level (30 % of the triangles) under 20 % of the screen's height, nothing under 0.5 %.
        static readonly float[] GuardArchLods = { .2f, .005f };

        // The door's glow (model frame, Blender x out / y along / z up -> Unity x, z, y; where and range times the door's
        // scale): (where, colour, range, intensity).
        static readonly (Vector3 at, Color colour, float range, float intensity)[] GuardArchLights =
        {
            (new Vector3(.4f, 2.4f, 0f), new Color(1f, .62f, .26f), 8f, 2.2f),    // inside the mouth, over the heap
            (new Vector3(4.2f, 1.6f, 0f), new Color(1f, .72f, .36f), 10f, 1.8f),  // low over the spill
        };

        static readonly Action<RoyalVaultDressing> GuardArchPieces = d =>
        {
            var fbx = Resources.Load<GameObject>(ModelFolder + HallZone + "/" + GuardArchModel);
            if (fbx == null)
            {
                Debug.LogWarning("[금고실 입히기] 보물 아치문 모델이 없습니다: " + GuardArchModel);
                return;
            }
            var root = new GameObject(GuardArchRoot).transform;
            root.SetParent(d.transform, false);
            int hung = 0;
            foreach (var (at, yaw, scale) in GuardArches)
            {
                var host = new GameObject("RV guard arch " + (hung + 1)).transform;
                host.SetParent(root, false);
                host.localPosition = at;
                host.localRotation = Quaternion.Euler(0f, yaw, 0f);
                var model = d.HangOn(host, fbx);
                if (model == null) continue;
                model.transform.parent.localScale *= scale;      // the pivot HangOn made (it undoes the host's scale)
                hung++;
                // The hall's shell casts no shadows (RoyalVaultLighting), so the sun reached into the mouth through the wall: the
                // door shades it itself, both sides of its faces (its barrel vault is a single skin).
                foreach (var r in model.GetComponentsInChildren<Renderer>(true)) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.TwoSided;
                var group = model.GetComponentInChildren<LODGroup>();
                if (group != null)
                {
                    var lods = group.GetLODs();
                    for (int i = 0; i < lods.Length && i < GuardArchLods.Length; i++) lods[i].screenRelativeTransitionHeight = GuardArchLods[i];
                    group.SetLODs(lods);
                }
                foreach (var (p, colour, range, intensity) in GuardArchLights)
                {
                    var go = new GameObject("Guard arch glow");
                    go.transform.SetParent(host, false);
                    go.transform.localPosition = p * scale;
                    var l = go.AddComponent<Light>();
                    l.type = LightType.Point;
                    l.shadows = LightShadows.None;
                    l.color = colour;
                    l.range = range * scale;
                    l.intensity = intensity;
                    l.bounceIntensity = 0f;
                    l.renderMode = LightRenderMode.ForcePixel;
                }
            }
            Debug.Log("[금고실 입히기] 보물 아치문 " + hung + "개");
        };

        // Under a guard arch (RoyalVaultGoldFloor leaves its mouth's floor and heap alone).
        public static bool InGuardArch(Transform t)
        {
            for (; t != null; t = t.parent)
                if (t.name == GuardArchRoot) return true;
            return false;
        }

        // 1 away from the doors, falling to 0 over a door's spill (section x, z): the coin floor's mounds times this.
        public static float GuardArchFlatten(float x, float z)
        {
            float f = 1f;
            foreach (var (at, _, scale) in GuardArches)
            {
                float outward = Mathf.Abs(x - at.x) / (SpillOut * scale), along = Mathf.Abs(z - at.z) / (SpillHalf * scale);
                float d = Mathf.Max(outward, along);              // 1 at the spill's edge: flat inside, the mounds back SpillBlend on
                f = Mathf.Min(f, Mathf.SmoothStep(0f, 1f, (d - 1f) * Mathf.Max(SpillOut, SpillHalf) * scale / SpillBlend));
            }
            return f;
        }
    }
}
