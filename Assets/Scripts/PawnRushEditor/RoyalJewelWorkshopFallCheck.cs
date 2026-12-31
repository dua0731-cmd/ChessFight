using System.Collections;
using System.Collections.Generic;
using System.Linq;
using ChessFight.Gameplay;
using UnityEngine;
using B = ChessFight.PawnRush.RoyalJewelWorkshopBuilder;
using T = ChessFight.PawnRush.RoyalJewelWorkshopTimes;

namespace ChessFight.PawnRush.Editor
{
    // R1123 (the user, 12-25: "체크포인트 데드존 누락된 부분 확인 해", "물에 떨어지면 뚫고 들어가고 물레방쪽은 아예 데드존이 없어"): the game's own pawn,
    // off the course at every place one falls from (-jwFalls). It stands on the checkpoint before, is let go over the drop,
    // and is put back the way the game does it (PlaytestSpawner: the highest checkpoint reached, after the zone's delay):
    // how deep under the water it was taken, how long after touching it, where it came back and that it stays there. Then a
    // pawn runs along both rows of grindstones: the water must not take one whose feet are on them.
    public static partial class RoyalJewelWorkshopFxCheck
    {
        static int fallBest;
        static Checkpoint fallBack;
        static KillVolume fallZone;
        static double fallAt;
        static float fallHips, fallLowest;

        static void FallReached(ICharacterDriver who, Checkpoint cp)
        {
            if (who != driver || cp.Order <= fallBest) return;
            fallBest = cp.Order;
            fallBack = cp;
        }

        static void FallTaken(ICharacterDriver who, KillVolume zone)
        {
            if (who != driver || fallZone != null) return;
            fallZone = zone;
            fallAt = Time.timeAsDouble;
            fallHips = Hips.y;
            fallLowest = Lowest();
        }

        static float Lowest() => frame.InverseTransformPoint(pawn.GetComponentsInChildren<Collider>().Where(c => c.enabled && !c.isTrigger).Select(c => c.bounds.min).OrderBy(p => p.y).First()).y;

        static IEnumerator FallsIn()
        {
            Log("");
            Log("== Falls with the game's pawn");
            Checkpoint.Reached += FallReached;
            KillVolume.Entered += FallTaken;
            var spots = placed.GetComponentsInChildren<CourseCheckpoint>(true).ToDictionary(c => c.Number);
            const float dry = float.NaN;
            var falls = new (string name, int cp, Vector3 from, float face)[]
            {
                ("pit 1, off the sieves", 0, V(-15f, .6f, 8.6f), dry),
                ("pit 2, off the causeway", 1, V(-28f, .6f, 20f), dry),
                ("the vat, over the yard's parapet", 2, V(-10f, 1.6f, 36f), B.VatY),
                ("the vat, off light 1", 3, V(15f, 5f, 39f), B.VatY),
                ("the vat, off the carts' lip", 4, V(21.5f, B.SawY + .6f, 53f), B.VatY),
                ("the vat, off light 2", 5, V(18f, 7f, 70f), B.VatY),
                ("trough 1, west of the stones", 6, V(25f, B.GrindY + .6f, 85f), B.TroughY),
                ("trough 1, east of the stones", 6, V(30.4f, B.GrindY + .6f, 92f), B.TroughY),
                ("trough 2, south of the stones", 7, V(12f, B.GrindY + .6f, 96.2f), B.TroughY),
                ("trough 2, north of the stones", 7, V(19f, B.GrindY + .6f, 99.9f), B.TroughY),
                ("the vat, off light 3", 8, V(14f, 11f, 102.6f), B.VatY),
                ("the vat, out of prism 1's frame", 9, V(24.5f, B.ShelfY, 122f), B.VatY),
                ("the vat, out of prism 2's frame", 10, V(12f, B.StandY, 130f), B.VatY),
                ("the vat, off the crown stand", 11, V(-14f, B.StandY + .6f, 127f), B.VatY),
            };
            foreach (var fall in falls)
            {
                // Off every checkpoint first: one already standing in it does not enter it again.
                Put(V(5f, .1f, 5f));
                var w = Wait(.2f); while (w.MoveNext()) yield return null;
                fallBest = int.MinValue;
                fallBack = null;
                var start = spots[fall.cp].GetComponent<Checkpoint>();
                Put(frame.InverseTransformPoint(start.RespawnPosition) + Vector3.up * .05f);
                w = Wait(.4f); while (w.MoveNext()) yield return null;
                int before = fallBest;
                fallZone = null;
                bool water = !float.IsNaN(fall.face);
                Aim(fall.from + V(-3.2f, 1.6f, -3.4f), V(fall.from.x, water ? fall.face : -3f, fall.from.z), 60f);
                Put(fall.from);
                double let = Time.timeAsDouble, touched = double.NaN;
                float deepest = float.MaxValue;
                while (fallZone == null && Time.timeAsDouble < let + 4.0)
                {
                    float low = Lowest();
                    deepest = Mathf.Min(deepest, low);
                    if (water && double.IsNaN(touched) && low < fall.face) touched = Time.timeAsDouble;
                    yield return null;
                }
                bool taken = fallZone != null;
                string zone = taken ? fallZone.name : "none";
                float delay = taken ? fallZone.RespawnDelay : -1f;
                if (fall.cp == 2 || fall.cp == 6) Shot("fall_" + fall.cp + "_" + (water ? "water" : "pit"));
                Vector3 back = Vector3.zero, after = Vector3.zero;
                bool again = false;
                float held = float.MaxValue;
                if (taken && fallBack != null)
                {
                    w = Wait(delay); while (w.MoveNext()) { held = Mathf.Min(held, Hips.y); yield return null; }
                    back = frame.InverseTransformPoint(fallBack.RespawnPosition);
                    driver.Teleport(fallBack.RespawnPosition, fallBack.transform.rotation);
                    for (int i = 0; i < 3; i++) yield return null;
                    fallZone = null;
                    w = Wait(1.2f); while (w.MoveNext()) yield return null;
                    after = Hips;
                    again = fallZone != null;
                }
                double sunk = water && !double.IsNaN(touched) ? fallAt - touched : 0.0;
                // (R1234: held up by the water while it waits - its hips never under a body's half)
                bool shallow = !water || fallLowest > fall.face - 1.2f && sunk < .15 && held > fall.face - .9f;
                bool home = before == fall.cp && fallBest == fall.cp && !again && Mathf.Abs(after.y - back.y) < 1.2f && new Vector2(after.x - back.x, after.z - back.z).magnitude < 1.5f;
                Check("fall: " + fall.name, taken && delay == T.Respawn && shallow && home,
                      zone + ", " + (taken ? F(fallAt - let) + " s after it was let go" : "not taken in 4 s, lowest y " + F(deepest)) +
                      (water ? "; " + F(sunk) + " s after touching the water, its lowest limb " + F(fall.face - fallLowest) + " m under, its hips " + F(fall.face - held) + " m under at the most while it waits" : "; hips at y " + F(fallHips)) +
                      "; back at checkpoint " + fallBest + (again ? " and taken again" : "") + ", stands at " + after.ToString("0.0"));
            }

            // Off the last sieve straight onto the causeway's foot, and off the causeway along the heap's side: both count.
            foreach (var (name, cp, from, way) in new[]
                     {
                         ("the causeway's foot, off the last sieve", 1, V(-24f, .3f, 10.9f), Vector3.zero),
                         ("off the causeway, hugging the heap", 2, V(-23.4f, .1f, 30.1f), Vector3.right),
                     })
            {
                Put(V(0f, .1f, 1f));
                var w = Wait(.3f); while (w.MoveNext()) yield return null;
                fallBest = int.MinValue;
                Put(from);
                if (way != Vector3.zero) Go(way);
                w = Wait(way != Vector3.zero ? 2.5f : .5f); while (w.MoveNext()) yield return null;
                Check("checkpoint " + cp + ": " + name, fallBest == cp, "reached " + fallBest + ", at " + Hips.ToString("0.0"));
            }

            // Along the rows, jumping at each step's end like a player would: taken only once it is really in the water.
            foreach (var (name, from, way) in new[]
                     {
                         ("row 1", V(B.RowX, B.GrindY + .1f, B.Row1Z0 - 1f), Vector3.forward),
                         ("row 2", V(B.Row2X1 + 1f, B.GrindY + .1f, B.Row2Z), Vector3.left),
                     })
            {
                float furthest = 0f, lowestOn = float.MaxValue;
                int wrong = 0, falls1 = 0;
                for (int run = 0; run < 3; run++)
                {
                    fallZone = null;
                    Put(from, way == Vector3.left ? -90f : 0f);
                    var w = Wait(.3f); while (w.MoveNext()) yield return null;
                    double until = Time.timeAsDouble + 16.0;
                    int step = 0;
                    while (fallZone == null && Time.timeAsDouble < until)
                    {
                        Vector3 h = Hips, off = h - from;
                        float along = Vector3.Dot(off, way), aside = Vector3.Dot(off, Vector3.Cross(Vector3.up, way));
                        furthest = Mathf.Max(furthest, along);
                        if (Mathf.Abs(aside) < .5f && h.y > B.GrindY) lowestOn = Mathf.Min(lowestOn, Lowest());
                        if (along > 21f) break;
                        Vector3 go = (way - Vector3.Cross(Vector3.up, way) * Mathf.Clamp(aside * 2f, -.6f, .6f)).normalized;
                        driver.SetCommand(new CharacterCommand { Move = frame.TransformDirection(go), Aim = frame.TransformDirection(way), Jump = run == 1 && step++ % 50 == 0 });
                        yield return null;
                    }
                    if (fallZone == null) continue;
                    falls1++;
                    if (fallHips > B.TroughY + .15f) wrong++;
                }
                driver.SetCommand(default);
                Check("the water takes nobody off the stones of " + name, wrong == 0,
                      "3 runs, " + F(furthest) + " m the furthest, " + falls1 + " fell in, " + wrong + " taken with the hips over the water; the lowest limb while on them y " + F(lowestOn) + " (the zone's top " + F(B.TroughY - T.WaterKill) + ")");
            }
            Checkpoint.Reached -= FallReached;
            KillVolume.Entered -= FallTaken;
            Put(V(0f, .1f, 3.5f));
        }
    }
}
