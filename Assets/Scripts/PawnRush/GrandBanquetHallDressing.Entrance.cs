using System;
using System.Collections.Generic;
using UnityEngine;

namespace ChessFight.PawnRush
{
    // R1176: the south doorway moved from the middle of the south wall to over the servery (GrandBanquetHallBuilder.Entrance).
    // The hall's shell was modelled with it in the middle; its parts trade places instead of being modelled again. The arch
    // and the stone behind it go to the new doorway, the two bays that stood there (panels below, windows above) fill the
    // middle, and the two pilasters east of the old doorway, with their capitals, sconces and banners, close the joints
    // beside those bays:
    //     bays      x  17, 26.2  ->  -7.8, 1.4
    //     pilasters x  12.4, 21.6 -> -3.2, 6
    // The stone behind the joints and under the arch is CourseFinish.Banquet's.
    public sealed partial class GrandBanquetHallDressing
    {
        const float BaysWest = 24.8f, PilastersWest = 15.6f;

        void MoveEntrance()
        {
            var arch = new Vector3(GrandBanquetHallBuilder.DoorX, GrandBanquetHallBuilder.EntryY, 0f);
            int moved = 0;
            // Every renderer of `model` on the south wall that `where` gives a way to go (its middle in the hall's frame).
            void Move(string model, Func<string, Vector3, Vector3> where)
            {
                var root = ModelOn(transform, model);
                if (root == null) return;
                var ways = new List<KeyValuePair<Transform, Vector3>>();
                foreach (var r in root.GetComponentsInChildren<MeshRenderer>(true))
                {
                    var way = where(r.name, transform.InverseTransformPoint(r.bounds.center));
                    if (way != Vector3.zero) ways.Add(new KeyValuePair<Transform, Vector3>(r.transform, way));
                }
                foreach (var w in ways)
                {
                    // a part that hangs under another one that goes too goes with it
                    bool carried = false;
                    foreach (var other in ways) carried |= other.Key != w.Key && w.Key.IsChildOf(other.Key);
                    if (carried) continue;
                    w.Key.position += transform.TransformVector(w.Value);
                    moved++;
                }
            }

            Move("bh_hall_entry", (name, at) => arch);
            Move("bh_hall_walls", (name, at) =>
                name.StartsWith("BH hall south door back", StringComparison.Ordinal) ? arch
                : at.z < 2f && at.x > 10f && (name.StartsWith("BH hall panel bay", StringComparison.Ordinal) || name.StartsWith("BH hall window bay", StringComparison.Ordinal))
                    ? new Vector3(-BaysWest, 0f, 0f) : Vector3.zero);
            // (the corner pilasters, x 30.8, and the east wall's stay)
            Move("bh_hall_pilasters", (name, at) => at.z < 4f && at.x > 9f && at.x < 24f ? new Vector3(-PilastersWest, 0f, 0f) : Vector3.zero);
            // the counter's old ramp lies under the stair
            var counter = ModelOn(transform, "bh_counter");
            if (counter != null)
                foreach (var r in counter.GetComponentsInChildren<MeshRenderer>(true))
                    if (r.name.StartsWith("BH1 counter ramp", StringComparison.Ordinal)) r.gameObject.SetActive(false);
            foreach (string model in new[] { "bh_hall_entry", "bh_hall_walls", "bh_hall_pilasters" })
            {
                var root = ModelOn(transform, model);
                if (root == null) continue;
                foreach (var g in root.GetComponentsInChildren<LODGroup>(true)) g.RecalculateBounds();
            }
            Debug.Log("[대연회장 입히기] 남쪽 문을 배식실 위로: 옮긴 조각 " + moved + "개");
        }
    }
}
