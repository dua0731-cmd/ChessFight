using System;
using System.Collections.Generic;
using ChessFight.Gameplay;
using ChessFight.PawnRush;
using ChessFight.RagdollLab;
using UnityEngine;
using B = ChessFight.PawnRush.GrandBanquetHallBuilder;

namespace ChessFight.BotPlay
{
    // The banquet hall's chandeliers on the prepared ways (R1152; RopeLine, LooseChandeliers): five ranks of two, there and back in
    // five seconds, the end of each rank's swing within a stride of where the next one's begins, and under every handover a floor:
    // the loft, a board, a board, the great chandelier's ring, a board, the balcony. By the people's pieces two or three bots jumped
    // for the same one in the same swing, or under somebody who was just coming in on the one before, and all of them went down:
    // half a minute a bot on the second board, where people take four seconds (12-25). So the bots go by the swings themselves
    // (RoutePilot.Crowns.cs): one to a swing, who says so beforehand, and straight on to the next rank's when that is nobody's.
    // Which of a rank's two will not hold they know when everybody can see it, not before.
    public sealed partial class RouteCourse
    {
        public sealed class Crowns
        {
            public const int Ranks = 5;
            public const float Reach = .6f;               // m from the hands that it is taken at
            const float Edge = .28f, Past = .32f;         // m from the brink that one stands at; from where its end hangs out to
            const double Same = 1.6;                      // s apart that two moments are of the same swing
            const double Quarter = 1.35;                  // s from its end to past its middle, where a loose one gives way

            readonly LooseChandeliers of;
            readonly RopeLine[,] ropes = new RopeLine[Ranks, 2];   // the west line's and the east line's
            struct Go { public int Rank, Line; public double At, Till; public RoutePilot Who; }
            readonly List<Go> goes = new List<Go>();

            Crowns(LooseChandeliers of) => this.of = of;

            public static Crowns Find(PawnRushSection section)
            {
                var of = section.GetComponentInChildren<LooseChandeliers>(true);
                if (of == null || !of.isActiveAndEnabled || of.Ranks != Ranks) return null;
                var s = new Crowns(of);
                for (int k = 0; k < Ranks; k++)
                {
                    RopeLine a = of.Loose(k), b = of.Fast(k);
                    if (a == null || b == null) return null;
                    bool west = a.Top.x < b.Top.x;
                    s.ropes[k, 0] = west ? a : b;
                    s.ropes[k, 1] = west ? b : a;
                }
                return s;
            }

            // ------------------------------------------------------------------ the floors: 0 the loft, 1..4 before each further rank, 5 the balcony

            public static float Floor(int deck) => deck == 0 ? B.LoftY : deck == 3 ? B.GreatY : deck == Ranks ? B.BalconyY : B.BeamY(deck == 4 ? 3 : deck - 1);
            static float Mid(int deck) => deck == 3 ? B.GreatZ : B.BeamZ(deck == 4 ? 3 : deck - 1);
            static float Chord(float x) => Mathf.Sqrt(Mathf.Max(.01f, B.GreatR * B.GreatR - x * x));
            public static bool Board(int deck) => deck == 1 || deck == 2 || deck == 4;
            public static float South(int deck, float x) => deck == 0 ? 0f : deck == 3 ? B.GreatZ - Chord(x) : deck == Ranks ? B.BalconyZ0 : Mid(deck) - B.BeamW * .5f;
            public static float North(int deck, float x) => deck == 0 ? B.ScreenZ : deck == 3 ? B.GreatZ + Chord(x) : deck == Ranks ? B.BalconyZ0 + 6f : Mid(deck) + B.BeamW * .5f;

            // Which of them those feet are on (-1: none; the loft only where the chandeliers are).
            public static int Deck(Vector3 p, float feet)
            {
                for (int d = 0; d <= Ranks; d++)
                {
                    float wide = d == 0 ? 5.6f : d == 3 ? B.GreatR + .1f : d == Ranks ? B.BalconyX : B.BeamX + .15f;
                    if (Mathf.Abs(feet - Floor(d)) < .4f && Mathf.Abs(p.x) < wide && p.z > South(d, p.x) - .3f && p.z < North(d, p.x) + .3f) return d;
                }
                return -1;
            }

            // ------------------------------------------------------------------ the swings

            // When it next hangs out to its end over the floor before it, or (north) over the one behind it.
            public double End(int k, int line, bool north, double t)
            {
                var r = ropes[k, line];
                return t + r.SecondsToEnd(r.transform.forward.z * r.SwingDegrees >= 0f == north, t);
            }

            // From one such moment into the next swing's time.
            public double Later(int k, int line) => 1.0 + ropes[k, line].Hold * (ropes[k, line].Held ? 1.0 : 0.0);

            public float Length(int k) => ropes[k, 0].Length;

            public bool Which(RopeLine r, out int k, out int line)
            {
                for (k = 0; k < Ranks; k++) for (line = 0; line < 2; line++) if (ropes[k, line] == r) return true;
                k = line = -1;
                return false;
            }

            // Where the hips are of whoever stands ready for it (section frame).
            public static Vector3 Take(int k, int line, float y)
            {
                float x = B.LinesX[line];
                return new Vector3(x, y, Mathf.Min(North(k, x) - Edge, B.ScreenZ + B.RopeAlong[k] - B.RopeEnd(k) + Past));
            }

            static Vector3 Hands(Vector3 hips, Vector3 facing) => hips + Vector3.up * Hang + facing * Behind;

            // From when to when it is in that one's reach, in the swing that is at its end at `at`.
            public void Window(int k, int line, double at, Vector3 origin, float stand, out double from, out double till)
            {
                var r = ropes[k, line];
                var hands = Hands(origin + Take(k, line, Floor(k) + stand), Vector3.forward);
                from = till = double.NaN;
                for (double t = at - 1.0; t <= at + 1.0 + r.Hold * (r.Held ? 1f : 0f); t += .04)
                {
                    if (r.Distance(hands, t, out _) < Reach) { if (double.IsNaN(from)) from = t; till = t; }
                    else if (!double.IsNaN(from) && t > at) break;
                }
                if (double.IsNaN(from)) { from = at - .1; till = at + .1; }
            }

            // Is it in reach of those hands now, and no other nearer?
            public bool Near(int k, int line, Vector3 hips, Vector3 facing, double t)
            {
                var hands = Hands(hips, facing);
                float mine = ropes[k, line].Distance(hands, t, out _);
                if (mine > Reach + .06f) return false;
                foreach (var o in RopeLine.All) if (o != null && o != ropes[k, line] && o.isActiveAndEnabled && o.Distance(hands, t, out _) < mine) return false;
                return true;
            }

            // Somebody else hangs on it.
            public bool Ridden(int k, int line, RagdollPawn me)
            {
                foreach (var p in RagdollPawn.All) if (p != null && p != me && p.HeldRope == ropes[k, line]) return true;
                return false;
            }

            // ------------------------------------------------------------------ whose swing it is

            public bool Free(int k, int line, double at, RoutePilot who, double now)
            {
                foreach (var g in goes) if (g.Who != who && Holds(g, now) && g.Rank == k && g.Line == line && Math.Abs(g.At - at) < Same) return false;
                return true;
            }

            static bool Holds(in Go g, double now) => g.Till > now && g.Till < now + 2.0;

            // (said again in every step: forgotten half a second after that)
            public void Say(int k, int line, double at, RoutePilot who, double now)
            {
                goes.RemoveAll(g => g.Who == who && g.Rank == k || !Holds(g, now));
                goes.Add(new Go { Rank = k, Line = line, At = at, Till = now + .5, Who = who });
            }

            public void Leave(RoutePilot who) => goes.RemoveAll(g => g.Who == who);

            // The line of a rank that holds, as far as everybody can see: 0 or 1; 2: both (the relief has wound them up); -1: not known.
            public int Safe(int k) => of.Relieved ? 2 : of.Fallen(k) || of.Proven(k) ? ropes[k, 0] == of.Fast(k) ? 0 : 1 : -1;

            // By when it will be known, because somebody else is on one of them or about to be (MaxValue: nobody is).
            public double Shown(int k, RoutePilot who, RagdollPawn me, double now)
            {
                double t = double.MaxValue;
                foreach (var g in goes) if (g.Who != who && Holds(g, now) && g.Rank == k) t = Math.Min(t, Math.Max(now, g.At + Quarter));
                if (Ridden(k, 0, me) || Ridden(k, 1, me)) t = Math.Min(t, now + Quarter);
                return t;
            }

            // Somebody takes this rank's from there at about that time.
            public bool Leaves(int k, int line, double at, RoutePilot who, double now) => !Free(k, line, at, who, now);
        }

        public Crowns Lights { get; private set; }     // (null: this course has none)
    }
}
