using System.Collections;
using System.Linq;
using ChessFight.Gameplay;
using ChessFight.Network;
using UnityEngine;
using B = ChessFight.PawnRush.RoyalJewelWorkshopBuilder;

namespace ChessFight.PawnRush.Editor
{
    // R1123 12-25 (the user: "먼저 간 사람이 빛 3구간에서 잘못 된 길로 갈 경우 이런 경우는 빛을 끄게 해"): a wrong branch goes out once
    // its frame has tipped - drawn no more, carrying nobody more, whoever is on it dropped - and only that one; a client
    // knows it from the byte it always got; a new round lights it again. A part of the Fx check (the first prism's stretch),
    // alone with -jwBranch, there under both clocks.
    public static partial class RoyalJewelWorkshopFxCheck
    {
        static string Lights(RoyalJewelWorkshopLight light) => string.Join(" ", Enumerable.Range(0, PrismFrames.Frames).Select(i => F(light.On(i))));

        static IEnumerator Till(System.Func<bool> done, float seconds)
        {
            double until = Time.timeAsDouble + seconds;
            while (Time.timeAsDouble < until && !done()) yield return null;
        }

        // Frame k has just tipped: its light, its ring.
        static IEnumerator WrongBranch(PrismFrames prisms, int k)
        {
            var light = placed.GetComponentInChildren<RoyalJewelWorkshopLight>();
            IEnumerator w = Wait(1f); while (w.MoveNext()) yield return null;
            bool others = Enumerable.Range(0, PrismFrames.Frames).All(i => i == k ? light.On(i) == 0f : light.On(i) == 1f);
            Check("wrong branch: its light goes out, the others stay", others, Lights(light));
            prisms.Mouth(k, out Vector3 mouth, out _, out Quaternion _);
            Aim(mouth + V(-3.6f, 2.2f, -3.4f), mouth + V(0f, .2f, 1f), 60f);
            w = Wait(.1f); while (w.MoveNext()) yield return null;
            Shot("prism_3b_out");
            int rides = prisms.WrongRides;
            Put(V(mouth.x, B.PolishY + .1f, mouth.z));
            float far = 0f, low = 99f;
            for (double until = Time.timeAsDouble + 1.5; Time.timeAsDouble < until;)
            {
                far = Mathf.Max(far, new Vector2(Hips.x - mouth.x, Hips.z - mouth.z).magnitude);
                low = Mathf.Min(low, Hips.y);
                yield return null;
            }
            Check("wrong branch: its ring carries nobody", far < .8f && low > B.PolishY && prisms.WrongRides == rides, "stood in it 1.5 s, moved " + F(far) + " m");
        }

        static IEnumerator BranchOnly()
        {
            var prisms = placed.GetComponentInChildren<PrismFrames>();
            var light = placed.GetComponentInChildren<RoyalJewelWorkshopLight>();
            var rides = placed.GetComponentInChildren<LightRides>();
            foreach (bool online in new[] { false, true })
            {
                ObstacleClock.UseOnlineSize(online);
                string at = online ? " (online clock)" : "";
                prisms.Clear();
                Put(V(0f, .1f, 3.5f));
                IEnumerator w = Till(() => Enumerable.Range(0, PrismFrames.Frames).All(i => light.On(i) == 1f), 3f); while (w.MoveNext()) yield return null;
                Check("a new round: all six lit" + at, Enumerable.Range(0, PrismFrames.Frames).All(i => light.On(i) == 1f), Lights(light));
                int right = prisms.RightOf(0), wrong = (right + 1) % PrismFrames.PerPrism, other = (right + 2) % PrismFrames.PerPrism;
                prisms.Mouth(wrong, out Vector3 mouth, out _, out Quaternion _);
                Aim(mouth + V(-3.6f, 2.6f, -4.4f), mouth + V(0f, .6f, 3f), 66f);
                Put(V(mouth.x, B.PolishY + .1f, mouth.z));
                w = Till(() => prisms.Tipped(wrong), 6f); while (w.MoveNext()) yield return null;
                Check("the first one's wrong ring tips its frame" + at, prisms.Tipped(wrong), "tipped " + prisms.Tipped(wrong));
                if (!online) for (int i = 0; i < 4; i++) { Shot("branch_1_going_out_" + i); w = Wait(.15f); while (w.MoveNext()) yield return null; }
                w = WrongBranch(prisms, wrong); while (w.MoveNext()) yield return null;

                // the other wrong branch goes out (its bit, as from the host) while somebody is on it
                prisms.Mouth(other, out Vector3 mouth2, out _, out Quaternion _);
                Put(V(mouth2.x, B.PolishY + .1f, mouth2.z));
                w = Till(() => rides.Riding > 0 && Hips.z > mouth2.z + 2.5f, 3f); while (w.MoveNext()) yield return null;
                bool rode = rides.Riding > 0;
                int let = prisms.LetGo;
                var bytes = new byte[1];
                var write = new NetBlock(bytes, 0, 1);
                prisms.WriteNet(ref write);
                bytes[0] |= (byte)(1 << other);
                var read = new NetBlock(bytes, 0, 1);
                prisms.ReadNet(ref read);
                Vector3 from = Hips;
                w = Till(() => Hips.y < from.y - 3f, 3f); while (w.MoveNext()) yield return null;
                Check("whoever is on a branch that goes out drops" + at, rode && prisms.LetGo == let + 1 && rides.Riding == 0 && Hips.y < from.y - 2.9f,
                      "rode " + rode + ", let go " + (prisms.LetGo - let) + ", from " + from.ToString("F1") + " to " + Hips.ToString("F1"));
                w = Wait(1f); while (w.MoveNext()) yield return null;
                Check("two out, the right one lit" + at, light.On(wrong) == 0f && light.On(other) == 0f && light.On(right) == 1f, Lights(light));
                Aim(B.Prism1 + V(-4.2f, 3.3f, -5.4f), B.Prism1 + V(0f, 1f, 3f), 66f);
                w = Wait(.2f); while (w.MoveNext()) yield return null;
                if (!online) Shot("branch_2_two_out");

                // the right ring still carries
                prisms.Mouth(right, out Vector3 mouth3, out _, out Quaternion _);
                Put(V(mouth3.x, B.PolishY + .1f, mouth3.z));
                w = Till(() => prisms.Lit(0), 6f); while (w.MoveNext()) yield return null;
                Check("the right ring still carries up" + at, prisms.Lit(0) && Hips.y > B.ShelfY, "lit " + prisms.Lit(0) + ", hips at " + Hips.ToString("F1"));
            }
            ObstacleClock.UseOnlineSize(false);
            prisms.Clear();
        }
    }
}
