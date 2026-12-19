using System.Collections.Generic;
using UnityEngine;
using Deck = ChessFight.BotPlay.WayMap.Deck;

namespace ChessFight.BotPlay
{
    // Walking about on a platform whose floor does not run straight across: the waiter's tray is a ring round its plate stack,
    // and a straight line to the far side of it runs into the stack (w_b13: bots pressed against the stack for seconds on the
    // way to a climb on its far side). Round by one spot of the floor that sees both ends.
    public sealed partial class WayPilot
    {
        readonly Dictionary<int, float> walkOf = new Dictionary<int, float>();
        Deck walkDeck;
        long walkStep = long.MinValue;
        int walkPiece = -1;

        // Its floor runs all the way from a to b (in the platform's frame): every 0.2 m of the line over a cell of that piece.
        bool DeckClear(Deck d, Vector3 a, Vector3 b, int piece)
        {
            float len = (b - a).magnitude;
            int n = Mathf.CeilToInt(len / .2f);
            for (int i = 1; i < n; i++)
            {
                int c = d.CellAt(Vector3.Lerp(a, b, i / (float)n), .45f);
                if (c < 0 || d.Comp[c] != piece) return false;
            }
            return true;
        }

        // The spot to go by on the way from a to b; -1: straight there (or no way round found).
        int DeckBy(Deck d, Vector3 a, Vector3 b, int piece, out float length)
        {
            length = (b - a).magnitude;
            if (DeckClear(d, a, b, piece)) return -1;
            float best = float.MaxValue;
            int pick = -1;
            for (int s = 0; s < d.NS; s++)
            {
                if (d.Comp[d.SpotCell[s]] != piece) continue;
                var p = d.SpotP[s];
                float l = (p - a).magnitude + (b - p).magnitude;
                if (l >= best || !DeckClear(d, a, p, piece) || !DeckClear(d, p, b, piece)) continue;
                best = l;
                pick = s;
            }
            length = pick >= 0 ? best : 30f;
            return pick;
        }

        // Metres to walk from where it stands to a cell of its piece (the same for a whole plan: kept by cell).
        float DeckWalk(int toCell)
        {
            long k = (long)System.Math.Floor(Time.timeAsDouble / WayMap.Dt);
            int piece = deck.Comp[cell];
            if (walkDeck != deck || walkStep != k || walkPiece != piece) { walkOf.Clear(); walkDeck = deck; walkStep = k; walkPiece = piece; }
            if (walkOf.TryGetValue(toCell, out float m)) return m;
            if (deck.Comp[toCell] != piece) m = (deck.Local(toCell) - local).magnitude;
            else DeckBy(deck, local, deck.Local(toCell), piece, out m);
            walkOf[toCell] = m;
            return m;
        }

        // Where to head now for a point on its platform: the point, or the spot to go round by.
        Vector3 DeckWay(Vector3 target, double T)
        {
            if (deck == null || cell < 0) return target;
            int piece = deck.Comp[cell];
            var b = deck.ToLocal(target, T);
            int c = deck.CellAt(b, .45f);
            if (c < 0 || deck.Comp[c] != piece) return target;
            int s = DeckBy(deck, local, b, piece, out _);
            return s >= 0 ? deck.At(deck.SpotP[s], T) : target;
        }

        // Its own speed over the ground under it (a platform's moving taken off).
        Vector3 OwnVel(double T)
        {
            var v = Flat(vel);
            if (deck != null) v -= Flat(deck.Vel(local, (long)System.Math.Floor(T / WayMap.Dt)));
            return v;
        }
    }
}
