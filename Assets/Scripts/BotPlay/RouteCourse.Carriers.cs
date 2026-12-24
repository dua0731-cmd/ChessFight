using System.Collections.Generic;
using ChessFight.PawnRush;
using ChessFight.RagdollLab;
using UnityEngine;
using Clip = ChessFight.BotPlay.RouteBook.Clip;
using Hall = ChessFight.PawnRush.KingsCabinetHall;

namespace ChessFight.BotPlay
{
    // The king's cabinet's two cash carriers on the prepared ways (R1152; CashCarrier): a handle waits before the gallery's edge
    // three seconds of every eight, whoever hangs on it is shot along its wire to the tower and lets go over the landing there.
    // A piece says where a person jumped at one and where they came down; the bots take whichever of the two is free, one
    // rider a run, by the carriers' own clock.
    public sealed partial class RouteCourse
    {
        public sealed class Haul { public int Act, On, Off; }          // what the body leaves the floor with; the looks it hangs from and to

        public sealed class Car
        {
            public CashCarrier Of;
            public Vector3 Berth;                      // the hips of whoever jumps at it
            public SmartBot Who;
            public double Until;
        }

        readonly List<Car> cars = new List<Car>();
        int hauls;

        // The section's frame: the wires run along x, from the gallery west to the tower.
        public static readonly Vector3 CarWay = Vector3.left;

        void FindCars(PawnRushSection section)
        {
            foreach (var c in section.GetComponentsInChildren<CashCarrier>(true))
                if (c.isActiveAndEnabled && c.Wire >= 0 && c.Wire < Hall.WireZ.Length)
                    cars.Add(new Car { Of = c, Berth = Origin + new Vector3(Hall.CarrierFrom + WayMap.PalmAhead, Hall.GalleryY + Book.Stand, Hall.WireZ[c.Wire]) });
        }

        // Is that stretch in the air a ride along one of the wires?
        bool FindHaul(Clip c, RouteBook.Hop h)
        {
            if (cars.Count == 0) return false;
            int on = -1, off = -1, n = 0;
            for (int j = h.A + 1; j < h.B; j++)
                if ((c.R[j].Keys & RouteBook.Hold) != 0) { if (on < 0) on = j; off = j; n++; }
            if (n < 16 || c.R[on].P.x < Hall.CarrierFrom - 1.5f || c.R[off].P.x > Hall.LandingX1 + 1f || Mathf.Abs(c.R[on].P.y - c.R[off].P.y) > .5f) return false;
            int act = -1;
            for (int i = 0; i < c.Acts.Length; i++) if (c.Acts[i].Row <= h.A && c.Acts[i].Land >= h.B) act = i;
            if (act < 0) return false;
            var a = asks[c.Index];
            if (a.Hauls == null) a.Hauls = new List<Haul>();
            a.Hauls.Add(new Haul { Act = act, On = on, Off = off });
            hauls++;
            return true;
        }

        public bool Hauls(Clip c) => asks[c.Index].Hauls != null;

        public Haul HaulAfter(Clip c, int from)
        {
            var list = asks[c.Index].Hauls;
            if (list != null) foreach (var x in list) if (x.Off > from) return x;
            return null;
        }

        // Is a carrier the next thing on the piece from that look on?
        bool NextHaul(Clip c, int r)
        {
            var x = HaulAfter(c, r);
            return x != null && c.Acts[x.Act].Row >= r && (x.Act == 0 || c.Acts[x.Act - 1].Row < r);
        }

        static float CarX(Car car, double t) => Hall.CarrierX(car.Of.Wire, t);

        // Seconds till its handle hangs before the gallery, and s more (0: it does now).
        public static float CarIn(Car car, double t, float s)
        {
            for (float u = 0f; u < Hall.CarrierCycle; u += .1f)
                if (CarX(car, t + u) > Hall.CarrierFrom - .04f && CarX(car, t + u + s) > Hall.CarrierFrom - .04f && CarX(car, t + u + s * .5f) > Hall.CarrierFrom - .04f) return u;
            return Hall.CarrierCycle;
        }

        // Over the landing: time to let go (a moment later it throws its rider off).
        public static bool CarOver(Car car, double t) => CarX(car, t) < Hall.CarrierTo + .35f;

        public Car CarHeld(RagdollPawn pawn)
        {
            if (cars.Count == 0) return null;
            for (int i = 0; i < 2; i++)
            {
                var hand = i == 0 ? pawn.handL : pawn.handR;
                if (hand == null || !hand.IsHolding || hand.HeldBody == null) continue;
                foreach (var c in cars) if (hand.HeldBody == c.Of.Body) return c;
            }
            return null;
        }

        // The carrier it takes, its own till it hangs on or has not asked for 1.5 s: the one that comes first for it. None free:
        // where it waits, some steps behind them (null).
        public Car CarFor(SmartBot who, Vector3 hips, double now, out Vector3 at)
        {
            Car mine = null;
            float best = float.MaxValue;
            foreach (var c in cars)
            {
                if (c.Who == who && c.Until > now) { mine = c; break; }
                if (c.Who != null && c.Who != who && c.Until > now) continue;
                var d = c.Berth - hips;
                d.y = 0f;
                float walk = d.magnitude / 3f, wait = walk + CarIn(c, now + walk, 1f);
                if (wait < best) { best = wait; mine = c; }
            }
            if (mine != null)
            {
                mine.Who = who;
                mine.Until = now + 1.5;
                at = mine.Berth;
                return mine;
            }
            best = float.MaxValue;
            at = hips;
            foreach (var c in cars)
                for (float back = 1.5f; back < 3.2f; back += .8f)
                    for (float side = -.8f; side < 3.3f; side += .8f)
                    {
                        var p = c.Berth - CarWay * back + Vector3.forward * side;
                        if (!eyes.StaticFloor(p - Vector3.up * Book.Stand, out float y) || Mathf.Abs(y + Book.Stand - p.y) > .3f || !Broad(p)) continue;
                        bool near = false;
                        foreach (var o in cars) near |= (o.Berth - p).sqrMagnitude < 1.3f * 1.3f;
                        if (near) continue;
                        var d = p - hips;
                        d.y = 0f;
                        float score = d.magnitude + Taken(p, who, hips) * 2f + back * .3f;
                        if (score < best) { best = score; at = p; }
                    }
            return null;
        }

        // It hangs on, or has given up: the next one's.
        public void LeaveCar(SmartBot who)
        {
            foreach (var c in cars) if (c.Who == who) c.Who = null;
        }
    }
}
