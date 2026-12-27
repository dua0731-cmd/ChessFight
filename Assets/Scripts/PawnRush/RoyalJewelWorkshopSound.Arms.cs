using System.Collections.Generic;
using ChessFight.Gameplay;
using UnityEngine;
using B = ChessFight.PawnRush.RoyalJewelWorkshopBuilder;
using T = ChessFight.PawnRush.RoyalJewelWorkshopTimes;

namespace ChessFight.PawnRush
{
    // R1123 12-27, sign 4 (and light 3 at the end of sign 5): the polishing arms over the lights (C31 - C34). A pad goes through
    // its light every half swing: a deep soft whoosh loudest just then, so its beat is heard before one steps in (C31); a creak
    // where it turns (C32), and what it flings off there dripping into the vat a while later (C34, as the water's rings:
    // RoyalJewelWorkshopWater.Drips). Whom it knocks out (C33) comes by CourseHitSound (Carts.cs). The light itself: Light.cs.
    public sealed partial class RoyalJewelWorkshopSound
    {
        const float SwingLead = .222f, DripsAfter = 1.4f, DripsApart = .18f;
        PolishArm[] arms = new PolishArm[0];
        readonly List<(float at, Vector3 where)> drops = new List<(float, Vector3)>();

        void FindArms() => arms = GetComponentsInChildren<PolishArm>(true);

        void Arms(double from, double to)
        {
            for (int i = drops.Count - 1; i >= 0; i--)
            {
                if (Time.time < drops[i].at) continue;
                Play(Take("JwLoftDrip", 4), drops[i].where, 3f, 18f, Random.Range(1f, 1.4f), Random.Range(.88f, 1.14f));
                drops.RemoveAt(i);
            }
            if (to <= from) return;
            const float half = T.ArmT * .5f;
            foreach (var arm in arms)
            {
                var way = arm != null ? arm.Way : null;
                if (way == null) continue;
                float shift = T.ArmPhase[arm.Index] * T.ArmT;
                float a = (float)T.Mod(from + shift, half), b = (float)T.Mod(to + shift, half);
                bool through = Crossed(a, b, half - SwingLead), turns = Crossed(a, b, half * .5f);
                if (!through && !turns) continue;
                Vector3 on = way.Point(arm.S, out Vector3 along) + Vector3.down * T.RideUp;
                along.y = 0f;
                Vector3 right = Vector3.Cross(Vector3.up, along.normalized);
                if (through) { Play("JwArmSwing", frame.TransformPoint(on), 3f, 22f); continue; }
                Vector3 pad = on + right * T.ArmSide(arm.Index, to);
                Play("JwArmTurn", frame.TransformPoint(pad + Vector3.up * .5f), 2f, 14f);
                for (int i = 0; i < 3; i++)
                    drops.Add((Time.time + DripsAfter + DripsApart * i, frame.TransformPoint(new Vector3(pad.x + Random.Range(-.8f, .8f), B.VatY, pad.z + Random.Range(-.8f, .8f)))));
            }
        }
    }
}
