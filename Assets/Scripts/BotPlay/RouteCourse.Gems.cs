using ChessFight.Gameplay;
using ChessFight.PawnRush;
using UnityEngine;
using Way = ChessFight.PawnRush.LightRides.Way;
using T = ChessFight.PawnRush.RoyalJewelWorkshopTimes;

namespace ChessFight.BotPlay
{
    // The jewel workshop's lights on the prepared ways (R1123; LightRides, JewelBeam, PrismFrames, PolishArm): whoever steps into a
    // light is carried along it over a gap. Three come from jewels, two of them with polishing arms that swing across and knock
    // riders out; then two prisms split theirs into three rings each, and only one of the three leads on, which the round decides
    // and nobody knows till somebody has come through or hangs in a wrong frame. Pieces lead up to them and on from them; into the
    // light, past the arms and through a ring the bots go by the lights themselves (RoutePilot.Lights.cs).
    public sealed partial class RouteCourse
    {
        public sealed class Gems
        {
            public const int Jewels = 3, Rings = PrismFrames.PerPrism, Groups = Jewels + PrismFrames.Frames / PrismFrames.PerPrism;
            const float NearJewel = 3.4f, NearRings = 3.2f;      // m from a mouth that it goes for it from
            const float Out = T.SideOut, Pad = T.ArmHit, SideV = T.SideV, Widest = 1.2f;     // (out of it past Out)

            readonly LightRides rides;
            readonly JewelBeam[] beams = new JewelBeam[Jewels];
            readonly PrismFrames prisms;
            readonly PolishArm[] arms;
            readonly Transform frame;
            readonly Vector3 origin;
            readonly Vector3[] mouth, into;               // on the floor, in the course's frame; the way it goes on from there
            readonly Way[] ways;                          // a mouth's own; a ring's as if it were the right one
            public readonly RouteSeats Tries;             // whoever goes for a ring nobody knows about yet

            Gems(LightRides rides, JewelBeam[] all, PrismFrames split, Vector3 origin)
            {
                this.rides = rides;
                frame = rides.transform;
                this.origin = origin;
                prisms = split;
                arms = rides.GetComponentsInChildren<PolishArm>(true);
                foreach (var b in all) beams[b.Index] = b;
                int n = Jewels + prisms.Count;
                mouth = new Vector3[n];
                into = new Vector3[n];
                ways = new Way[n];
                for (int m = 0; m < n; m++)
                {
                    Vector3 at, half;
                    Quaternion turn;
                    if (m < Jewels) { beams[m].Mouth(0.0, out at, out half, out turn); ways[m] = beams[m].Way; }
                    else { prisms.Mouth(m - Jewels, out at, out half, out turn); ways[m] = new Way(prisms.Corners(m - Jewels, true)); }
                    at.y -= (T.MouthLow + T.MouthHigh) * .5f;
                    mouth[m] = frame.TransformPoint(at) - origin;
                    into[m] = Flat(frame.TransformDirection(turn * Vector3.forward)).normalized;
                }
                Tries = new RouteSeats(n, 1);
            }

            public static Gems Find(PawnRushSection section, Vector3 origin)
            {
                var rides = section.GetComponentInChildren<LightRides>(true);
                if (rides == null || !rides.isActiveAndEnabled || !T.LightsFixed) return null;
                var all = rides.GetComponentsInChildren<JewelBeam>(true);
                var split = rides.GetComponentInChildren<PrismFrames>(true);
                return all.Length == Jewels && split != null && split.Count == PrismFrames.Frames ? new Gems(rides, all, split, origin) : null;
            }

            // The mouths of a group: a jewel's one, a prism's three.
            public static int First(int group) => group < Jewels ? group : Jewels + (group - Jewels) * Rings;
            public static int End(int group) => group < Jewels ? group + 1 : First(group) + Rings;
            public static bool Ring(int m) => m >= Jewels;

            public Vector3 Mouth(int m) => mouth[m];
            public Vector3 Into(int m) => into[m];
            // Off the floor in front of a jewel's plate, over the vat (2 m on from the first's middle, 3 m from the others'; the yard's
            // parapet leaves the plate's own width open).
            public Vector3 Off(int m) => mouth[m] + Flat(frame.forward).normalized * 3.6f;

            // The lights whose mouth is near those feet, on their floor (-1: none).
            public int Group(Vector3 p, float feet)
            {
                for (int g = 0; g < Groups; g++)
                {
                    float near = g < Jewels ? NearJewel : NearRings;
                    for (int m = First(g); m < End(g); m++)
                        if (Mathf.Abs(feet - mouth[m].y) < .6f && Flat(p - mouth[m]).sqrMagnitude < near * near) return g;
                }
                return -1;
            }

            // Has it carried that one to its end this round (it takes them no more; 12-27)? A mouth's number is its light's.
            public bool Used(int m, ICharacterDriver who) => who != null && rides.Used(who, m);

            // Does anybody know which ring of a prism leads on (its lamp is lit)?
            public int Known(int group) => prisms.Lit(group - Jewels) ? First(group) + prisms.RightOf(group - Jewels) : -1;
            public bool Dead(int m) => Ring(m) && prisms.Tipped(m - Jewels);

            // The light those hips are carried along (-1: none), how far along it, how far to its right, its way there.
            public int On(Vector3 hips, out float s, out float side, out Vector3 right)
            {
                var p = frame.InverseTransformPoint(hips);
                int best = -1;
                float least = Out + .8f;
                s = side = 0f;
                right = Vector3.right;
                for (int m = 0; m < ways.Length; m++)
                {
                    float at = ways[m].Nearest(p, out float far);
                    if (far >= least) continue;
                    least = far;
                    best = m;
                    s = at;
                }
                if (best < 0) return -1;
                var on = ways[best].Point(s, out Vector3 dir);
                var across = Vector3.Cross(Vector3.up, dir);
                across = across.sqrMagnitude > 1e-6f ? across.normalized : Vector3.right;
                side = Vector3.Dot(p - on, across);
                right = frame.TransformDirection(across);
                return best;
            }

            // The most room (m, over what it takes) there can be to every arm still ahead on light m for one at `s` along it, `side`
            // across and so fast at time t, and which place across (`aim`) to make for first. No arm ahead: 9.
            public float Room(int m, float s, float side, float v, bool sprint, double t, float was, out float aim, int next = 0)
            {
                aim = 0f;
                if (m >= Jewels) return 9f;
                PolishArm arm = null;
                foreach (var a in arms) if (a.Beam == beams[m] && a.S > s + (next > 0 ? T.ArmAlong : -T.ArmAlong) && (arm == null || a.S < arm.S)) arm = a;
                if (arm == null || next > 1) return 9f;
                float best = float.MinValue, top = sprint ? T.SprintV : T.RideV, up = Mathf.Abs(top - v) / T.RideAccel, gone = (v + top) * .5f * up;
                for (float to = -Widest; to <= Widest + .01f; to += .2f)
                {
                    float room = 9f, at = side, last = 0f;
                    // (as it is met by its front, its middle and its back)
                    for (int k = -1; k <= 1; k++)
                    {
                        float far = Mathf.Max(0f, arm.S - s + k * T.ArmAlong);
                        last = far <= gone ? far / Mathf.Max(3f, (v + top) * .5f) : up + (far - gone) / top;
                        at = Mathf.MoveTowards(side, to, SideV * last);
                        room = Mathf.Min(room, Mathf.Abs(at - T.ArmSide(arm.Index, t + last)) - Pad);
                    }
                    if (room > best) room = Mathf.Min(room, Room(m, arm.S, at, Mathf.Max(v, last > up ? top : v), sprint, t + last, 0f, out _, next + 1));
                    // (more than half a metre is as good as any; then rather where it was going, and the middle)
                    room = Mathf.Min(room, .5f) - Mathf.Abs(to - was) * .04f - Mathf.Abs(to) * .03f;
                    if (room <= best) continue;
                    best = room;
                    aim = to;
                }
                return best;
            }

            // s till the next arm on it is met at that speed (99: none ahead).
            public float Meets(int m, float s, float v)
            {
                float soon = 99f;
                if (m < Jewels) foreach (var a in arms) if (a.Beam == beams[m] && a.S > s - T.ArmAlong) soon = Mathf.Min(soon, (a.S - s) / Mathf.Max(3f, v));
                return soon;
            }
        }

        public Gems Beams { get; private set; }     // (null: this course has none)
    }
}
