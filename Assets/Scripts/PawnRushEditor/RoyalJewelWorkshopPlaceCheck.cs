using System.Collections;
using System.Linq;
using UnityEngine;
using B = ChessFight.PawnRush.RoyalJewelWorkshopBuilder;
using T = ChessFight.PawnRush.RoyalJewelWorkshopTimes;

namespace ChessFight.PawnRush.Editor
{
    // R1123 12-25 (second round): pictures of the three places the user marked - the saw and its cart at the east wall, a
    // light where it leaves the ceiling, the ground under the claws. A part of the Fx check, only with -jwPlaces.
    public static partial class RoyalJewelWorkshopFxCheck
    {
        // A picture's cost with and without those objects (the best of some rounds each: other programs run beside it).
        static void Costs(string name, params string[] without)
        {
            var those = placed.GetComponentsInChildren<Transform>(true).Where(t => without.Contains(t.name) && t.gameObject.activeSelf).Select(t => t.gameObject).ToArray();
            float with = 1e9f, less = 1e9f;
            for (int round = 0; round < 4; round++)
            {
                with = Mathf.Min(with, DrawMs());
                foreach (var g in those) g.SetActive(false);
                less = Mathf.Min(less, DrawMs());
                foreach (var g in those) g.SetActive(true);
            }
            Log("      " + name + ": " + with.ToString("0.0") + " ms a picture (1920x1080)" + (those.Length > 0 ? ", " + less.ToString("0.0") + " without " + string.Join(", ", those.Select(g => g.name)) : ""));
        }

        static IEnumerator Places()
        {
            IEnumerator w;
            float z = T.CartZ[0];
            const double saw = T.CartLoad + T.CartGo;

            // ③ the first cart: coming in, sawn, going back
            Put(V(26f, B.SawY + .1f, 64f));
            Aim(V(26.6f, 11.2f, z - 5.4f), V(31.2f, 6.2f, z - .4f), 40f);
            w = Wait(1f); while (w.MoveNext()) yield return null;
            foreach (var (name, at) in new[] { ("saw_1_coming", saw - .5), ("saw_2_in", saw + .4), ("saw_3_in", saw + .47), ("saw_4_in", saw + .54) })
            {
                w = Until(at - T.CartAt[0], T.CartT); while (w.MoveNext()) yield return null;
                Shot(name);
            }
            foreach (var (name, eye, to, view, at) in new[]
            {
                ("saw_5_side", V(29.4f, 7.6f, z - 3.4f), V(32f, 6.4f, z - .6f), 60f, saw + 1.0),
                ("saw_6_front", V(24.6f, 7.4f, z + 2.4f), V(32f, 5.9f, z), 50f, saw - 1.2),
                ("saw_7_low", V(26.2f, 5.3f, z - 3.6f), V(31f, 5.6f, z), 55f, saw + 1.0),
                ("saw_8_gone", V(27.4f, 7.2f, z - 3.2f), V(32f, 5.9f, z), 55f, .7),
                ("saw_9_row", V(22f, 9.5f, 41f), V(28f, 4.4f, 56f), 66f, saw + 1.0),
            })
            {
                Aim(eye, to, view);
                w = Until(at - T.CartAt[0], T.CartT); while (w.MoveNext()) yield return null;
                Shot(name);
            }

            // ⑥ ⑦ the prisms' lights, where they come out of the ceiling
            Put(V(24f, B.PolishY + .1f, 109f));
            foreach (var (name, eye, to, view) in new[]
            {
                ("ceiling_1_from_floor", V(24.2f, B.PolishY + 2.2f, 108.2f), V(26.4f, 34f, 112.3f), 60f),
                ("ceiling_2_near", V(24.6f, 32f, 109.6f), V(26.5f, 38f, 112.5f), 50f),
                ("ceiling_3_whole", V(20f, B.PolishY + 5f, 104f), V(26.5f, 27f, 113f), 70f),
                ("ceiling_4_second", V(20.4f, 31.6f, 128.6f), V(23f, 38f, 131f), 50f),
                ("ceiling_5_second_from_shelf", V(25.5f, B.ShelfY + 2.2f, 126.5f), V(23f, 35f, 131f), 62f),
            })
            {
                Aim(eye, to, view);
                w = Wait(.4f); while (w.MoveNext()) yield return null;
                Shot(name);
            }

            Aim(V(20f, B.PolishY + 5f, 104f), V(26.5f, 27f, 113f), 70f);
            w = Wait(.2f); while (w.MoveNext()) yield return null;
            Costs("ceiling_3_whole", "JW ceiling stone 1 (light goes through it)", "JW ceiling stone 2 (light goes through it)");

            // ① the claws' pit
            Put(V(-29.5f, .1f, 7f));
            foreach (var (name, eye, to, view) in new[]
            {
                ("pit_1_from_lip", V(-28f, 6.5f, 9f), V(-28.6f, -8f, 20.5f), 58f),
                ("pit_2_from_causeway", V(-22.4f, 4.2f, 14f), V(-28.6f, -6.6f, 21f), 62f),
                ("pit_3_north_end", V(-26.5f, 5f, 33f), V(-28.6f, -7f, 20f), 60f),
                ("pit_4_falling", V(-28.4f, -2f, 13.4f), V(-28.6f, -7f, 21f), 68f),
                ("pit_5_other_pit", V(-2.4f, 5f, 11.5f), V(-14f, -7f, 4f), 62f),
                ("pit_6_whole", V(-15f, 7f, 7f), V(-25f, 1f, 24f), 66f),
            })
            {
                Aim(eye, to, view);
                w = Wait(.4f); while (w.MoveNext()) yield return null;
                Shot(name);
                Costs(name);
            }
        }
    }
}
