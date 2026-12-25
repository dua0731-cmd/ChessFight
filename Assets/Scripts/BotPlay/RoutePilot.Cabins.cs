using ChessFight.RagdollLab;
using UnityEngine;
using H = ChessFight.PawnRush.KingsCabinetHall;

namespace ChessFight.BotPlay
{
    // Up the cabinet's paternoster: its cabins stand level with the tower's waist 1.6 of every 3 seconds, three pawns to one. The
    // first three in line before the way up go in as one comes level, each to a corner of its own, and out on the tower's top
    // two floors on (a person's pieces fit one moment each, and two bots before the cabin had none of them for a minute).
    // Whoever a wrong tube has let go on the balcony at the waist's far side goes round the tower to it, the way the arrows on
    // the floor lead.
    public sealed partial class RoutePilot
    {
        const float CabinDoor = H.PaterX1, CabinFront = CabinDoor + .75f;   // the cabins' open side; where the first three wait
        const float CabinIn = .7f;                    // s from there to right inside
        const float CabinWide = H.CabinZ * .5f - .22f;   // m to either side of its middle that a body gets in
        const double CabinsFor = 60.0, CabinsOff = 6.0;
        static readonly Vector2[] CabinSpots = { new Vector2(1.95f, -.42f), new Vector2(1.95f, .42f), new Vector2(3.0f, 0f) };   // (x; z from its middle)

        void LeaveCabins(double off = 0.0)
        {
            if (device != Device.Cabins) return;
            course.CabinLine.Leave(this);
            course.CabinSeats.Leave(this);
            Release(Device.Cabins, off);
        }

        // The cabin those feet are in (-1: none).
        static int CabinOf(Vector3 p, float feet, double T)
        {
            if (p.x < H.PaterX0 || p.x > CabinDoor + .05f) return -1;
            for (int i = 0; i < H.Cabins; i++)
            {
                var at = H.Cabin(i, T);
                if (feet > at.x - .35f && feet < at.x + 1.1f && Mathf.Abs(p.z - at.y) < H.CabinZ * .5f) return i;
            }
            return -1;
        }

        // On the ring round the tower's waist, or on the balcony the wrong tubes lead to?
        static bool OnWaist(Vector3 p)
        {
            float r = new Vector2(p.x - H.CX, p.z - H.CZ).magnitude;
            return r > H.TowerIn - .2f && r < H.WaistOut + .2f || p.x > H.BalconyX0 && p.x < H.BalconyX1 + .3f && p.z > H.BalconyZ0 && p.z < H.BalconyZ1;
        }

        // Along the ring to its east side, by the south unless it is on the north-east quarter.
        void RoundTower(ref PawnInput input, Vector3 p)
        {
            const float Middle = (H.TowerIn + H.WaistOut) * .5f;
            float at = Mathf.Atan2(p.z - H.CZ, p.x - H.CX) * Mathf.Rad2Deg;        // 0 east, 90 north
            float r = new Vector2(p.x - H.CX, p.z - H.CZ).magnitude;
            float next = r > H.WaistOut + .3f ? -172f : at > 0f && at < 100f ? Mathf.Max(0f, at - 28f) : Mathf.Min(0f, (at > 0f ? at - 360f : at) + 28f);
            var to = new Vector3(H.CX + Middle * Mathf.Cos(next * Mathf.Deg2Rad), p.y, H.CZ + Middle * Mathf.Sin(next * Mathf.Deg2Rad));
            GoTo(ref input, course.Origin + to, WayMap.RunTop);
        }

        // True: nothing else steers now.
        bool Cabins(ref PawnInput input, double T)
        {
            if (course.CabinLine == null) return false;
            var p = hips - course.Origin;
            float feet = p.y - course.Book.Stand;
            int cabin = CabinOf(p, feet, T);
            bool before = Mathf.Abs(feet - H.WaistY) < .5f && p.x > CabinDoor && p.x < H.LandingX1 && p.z > H.LandingZ0 - .3f && p.z < H.LandingZ1 + .3f;
            bool round = cabin < 0 && !before && Mathf.Abs(feet - H.WaistY) < .5f && ground && OnWaist(p);
            if (cabin < 0 && !before && !round && !(device == Device.Cabins && !ground && p.x < CabinFront + .3f && p.x > H.PaterX0)) { LeaveCabins(); return false; }
            if (!Engage(Device.Cabins, T, "파터노스터 타기")) return false;
            if (round) { course.CabinLine.Leave(this); RoundTower(ref input, p); return true; }
            if (cabin >= 0) { Within(ref input, cabin, p, T); return true; }
            if (!before) { Move(ref input, Vector3.left * WayMap.RunTop, false); return true; }
            if (T - deviceFrom > CabinsFor) { LeaveCabins(CabinsOff); return false; }
            int n = course.CabinLine.At(this, T);
            float u = (float)(T % H.PaterCycle);
            // the one that is level here while there is still time to get in, or the one after it
            int next = Mathf.RoundToInt((float)(1.0 - System.Math.Floor(T / H.PaterCycle))) - (u > H.PaterDwell - CabinIn ? 1 : 0);
            next = (next % H.Cabins + H.Cabins) % H.Cabins;
            int seat = -1;
            if (n < CabinSpots.Length)
            {
                seat = course.CabinSeats.Of(next, this, T);
                for (int i = 0; i < CabinSpots.Length && seat < 0; i++) if (course.CabinSeats.Open(next, i, this, T)) seat = i;
                if (seat >= 0) course.CabinSeats.Take(next, seat, this, T);
            }
            Vector3 to;
            if (seat >= 0)
            {
                var place = CabinSpots[seat];
                if (Mathf.Abs(H.Cabin(next, T).x - H.WaistY) < .12f && Mathf.Abs(p.z - H.PaterUpZ) < CabinWide && p.x < CabinFront + .8f)
                {
                    // in, to its corner
                    Move(ref input, Flat(new Vector3(place.x, 0f, H.PaterUpZ + place.y) - p).normalized * WayMap.RunTop, false);
                    return true;
                }
                to = new Vector3(CabinFront + (place.y == 0f ? .6f : 0f), p.y, H.PaterUpZ + place.y * 1.4f);
            }
            else
            {
                n = Mathf.Max(0, n - CabinSpots.Length);
                to = new Vector3(CabinFront + 1.2f + .7f * (n / 2), p.y, H.PaterUpZ + (n % 2 == 0 ? -.45f : .45f));
            }
            Waiting = true;
            // (its turn, but beside the doorway by a hand's breadth: near enough to its place for it, and never let in. One stood there
            // for 57 s, 12-25)
            if (seat >= 0 && Mathf.Abs(p.z - H.PaterUpZ) > CabinWide - .1f) GoTo(ref input, course.Origin + to, WayMap.RunTop);
            else StandBy(ref input, course.Origin + to, Vector3.left, keeps: .4f);
            return true;
        }

        // In a cabin: still in its corner, out where it stands level with the tower's top.
        void Within(ref PawnInput input, int cabin, Vector3 p, double T)
        {
            course.CabinLine.Leave(this);
            var at = H.Cabin(cabin, T);
            float u = (float)(T % H.PaterCycle);
            if (Mathf.Abs(at.x - H.TopY) < .12f && (u < H.PaterDwell - .2f || u > H.PaterDwell))
            {
                Move(ref input, new Vector3(WayMap.RunTop, 0f, 0f), false);
                return;
            }
            int seat = course.CabinSeats.Of(cabin, this, T);
            float least = float.MaxValue;
            if (seat < 0)
                for (int i = 0; i < CabinSpots.Length; i++)
                {
                    float d = (new Vector2(p.x, p.z - at.y) - CabinSpots[i]).sqrMagnitude;
                    if (d < least && course.CabinSeats.Open(cabin, i, this, T)) { least = d; seat = i; }
                }
            Waiting = true;
            input.aim = Vector3.right;
            if (seat < 0) return;
            course.CabinSeats.Take(cabin, seat, this, T);
            var off = new Vector3(CabinSpots[seat].x - p.x, 0f, at.y + CabinSpots[seat].y - p.z);
            if (off.magnitude > .12f) Move(ref input, off * 3f, false);
        }
    }
}
