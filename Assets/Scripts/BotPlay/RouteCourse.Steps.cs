using System;
using System.Collections.Generic;
using ChessFight.PawnRush;
using UnityEngine;

namespace ChessFight.BotPlay
{
    public sealed partial class RouteCourse
    {
        // Things of this course to leap over from one to the next above a depth (Stones.cs), and who has which place on them and in
        // the line before them (RoutePilot.Stones.cs).
        public sealed class Passage
        {
            public readonly Stones S;
            public readonly RouteSeats Tops, Line;
            readonly ChapelRound round;

            public Passage(Stones s, ChapelRound round = null)
            {
                S = s;
                this.round = round;
                Tops = new RouteSeats(s.All, s.Room);
                Line = new RouteSeats(1, Mathf.Max(1, s.Places));
            }

            // Once a frame, whoever is there.
            public void Ask(double t)
            {
                if (round != null && S is ChapelStones c) c.Seed = round.Seed;
                S.Ask(t);
            }
        }

        public readonly List<Passage> Passages = new List<Passage>();
        // The Royal Chapel's round (null: another course), and who has which place on its keyboards' notes (RoutePilot.Keys.cs) and in the
        // hollows of its stairs' shells (RoutePilot.Waves.cs).
        public ChapelRound Chapel;
        public RouteSeats KeySeats, Hollows, Doorways;

        // Do feet there stand before the chapel's trumpets?
        public bool BeforeTrumpets(Vector3 feet)
        {
            foreach (var w in Passages) if (w.S is TrumpetStones) return w.S.Before(feet);
            return false;
        }

        void FindPassages(PawnRushSection section)
        {
            var chapel = Chapel = section.GetComponentInChildren<ChapelRound>(true);
            if (chapel != null)
            {
                KeySeats = new RouteSeats(48, 3);
                Hollows = new RouteSeats(10, 2);
                Doorways = new RouteSeats(3, 5);
                Passages.Add(new Passage(new DishStones(), chapel));
                Passages.Add(new Passage(new TrumpetStones(), chapel));
                Passages.Add(new Passage(new CenserStones(), chapel));
            }
            var drums = section.GetComponentsInChildren<GardenDrumDip>(true);
            if (drums.Length == RoyalWaterGardenBuilder.PlatformCount)
            {
                Array.Sort(drums, (a, b) => a.transform.position.x.CompareTo(b.transform.position.x));
                Passages.Add(new Passage(new DrumStones(drums, Origin)));
            }
            if (section.GetComponentInChildren<SwingingSieve>(true) != null) Passages.Add(new Passage(new SieveStones()));
            if (section.GetComponentInChildren<GrindstoneTop>(true) != null)
                for (int row = 0; row < 2; row++) Passages.Add(new Passage(new GrindStones(row)));
        }
    }
}
