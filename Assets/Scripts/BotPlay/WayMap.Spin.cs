using ChessFight.PawnRush;
using UnityEngine;

namespace ChessFight.BotPlay
{
    // A revolving door (RevolvingDoor: the portrait gallery's portrait door): four wings on a kinematic rotor that turns
    // only while somebody holds a wing and pushes it (a quarter in 2 s alone), and back a quarter from the passage side by a
    // servant every 10 s. Standing still at the map's making, its wings are walls: the gallery's quarter and the passage's
    // were two floors with no way between (12-19 s6: way_breaks "76m(11.7,2.8,233.4)", the one break left). From the floor
    // in one quarter (0.8 - 2.1 m from the hub) a way by the hands to the floor the same place a quarter round lands next
    // to, out past the drum (3.1 m): turned clockwise and turned back (WayPilot.Spin.cs pushes it).
    public sealed partial class WayMap
    {
        public const byte HandSpin = 3;

        void SpinLinks()
        {
            int made = 0;
            foreach (var door in Object.FindObjectsByType<RevolvingDoor>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
            {
                Rigidbody rotor;
                try { rotor = WayDangers.Read<Rigidbody>(door, "rotor"); }
                catch (System.Exception) { continue; }
                if (rotor == null) continue;
                var c = door.transform.position;
                for (int k = 0; k < 2; k++)
                {
                    float sign = k == 0 ? 1f : -1f;
                    var x = new Hand { Kind = HandSpin, Body = door.transform, Rb = rotor, Origin = c, Frame = door.transform.rotation, Sign = sign };
                    var turn = Quaternion.AngleAxis(90f * sign, door.transform.up);
                    int before = made;
                    for (int n = 0; n < N; n++)
                    {
                        if (Shut[n] || ((Ix(P[n].x) + Iz(P[n].z)) & 1) != 0) continue;
                        var q = P[n] - c;
                        if (Mathf.Abs(q.y) > .6f) continue;
                        q.y = 0f;
                        float r = q.magnitude;
                        if (r < .8f || r > 2.1f) continue;
                        var round = turn * q;
                        int to = NodeNear(c + round / r * 3.1f + Vector3.up * P[n].y - Vector3.up * c.y, .9f, .6f);
                        if (to < 0 || to == n || Shut[to]) continue;
                        float secs = 2.5f + (P[to] - P[n]).magnitude / RunTop;
                        int l = AddLink(n, to, How.Push, secs, 0f, secs + 3f);
                        hands[l] = x;
                        x.Links.Add(l);
                        made++;
                    }
                    if (made > before) handDevices.Add(x);
                }
            }
            if (made > 0) BuildText += $" spins={made}";
        }
    }
}
