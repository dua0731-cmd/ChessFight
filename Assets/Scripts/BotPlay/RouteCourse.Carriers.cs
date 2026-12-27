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
    // The bots take whichever of the two is free, one rider a run, by the carriers' own clock (RoutePilot.Carriers.cs).
    public sealed partial class RouteCourse
    {
        public sealed class Car
        {
            public CashCarrier Of;
            public Vector3 Berth;                      // the hips of whoever jumps at it
            public SmartBot Who;
            public double Until;
        }

        readonly List<Car> cars = new List<Car>();
        public bool HasCars => cars.Count > 0;

        // The section's frame: the wires run along x, from the gallery west to the tower.
        public static readonly Vector3 CarWay = Vector3.left;

        // Who waits for the paternoster's cabins, and who has which place in one (null: this course has none).
        public RouteLine CabinLine { get; private set; }
        public RouteSeats CabinSeats { get; private set; }

        void FindCars(PawnRushSection section)
        {
            if (section.GetComponentsInChildren<PaternosterCabin>(true).Length == Hall.Cabins)
            {
                CabinLine = new RouteLine(0);
                CabinSeats = new RouteSeats(Hall.Cabins, 3);
            }
            foreach (var c in section.GetComponentsInChildren<CashCarrier>(true))
                if (c.isActiveAndEnabled && c.Wire >= 0 && c.Wire < Hall.WireZ.Length)
                    cars.Add(new Car { Of = c, Berth = Origin + new Vector3(Hall.CarrierFrom + WayMap.PalmAhead, Hall.GalleryY + Book.Stand, Hall.WireZ[c.Wire]) });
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
                for (float back = 2.1f; back < 3.8f; back += .8f)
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
