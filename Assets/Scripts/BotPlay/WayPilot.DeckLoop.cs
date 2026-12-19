using System.Collections.Generic;
using UnityEngine;

namespace ChessFight.BotPlay
{
    // A deck boarded and stepped off again at once, over and over (R9, whole matches mr10 12-19): on the banquet's long table
    // the plates ("BH plate 2 - 4", the tablecloth trick's rocking decks) were boarded and left within 0.5 s, the bot back on
    // the table a few centimetres from where it boarded - 414 boardings and 492 step-offs in the minute before ten rescues
    // on the table (x ~20), W3 eighteen times in 8 s. A boarding left within 2 s and 1.2 m of where it was made counts as a
    // short ride; the third within 25 s puts that deck off for this bot for 20 s (each change onto it priced 6 s more in
    // its search - Price), so the plan goes round or over it. Logs way_deck_loop (deck, rides, pos).
    public sealed partial class WayPilot
    {
        readonly Dictionary<WayMap.Deck, List<double>> deckRides = new Dictionary<WayMap.Deck, List<double>>();
        readonly Dictionary<WayMap.Deck, double> deckOff = new Dictionary<WayMap.Deck, double>();
        WayMap.Deck boardedDeck;
        double boardedAt = -99;
        Vector3 boardedFeet;
        public int DeckLoops;

        // (Arrived: a step's landing - onto a deck, or off one onto the floor)
        void DeckLoopNote(Leap l, double T)
        {
            if (l == null) return;
            if (l.To != null)
            {
                boardedDeck = l.To;
                boardedAt = T;
                boardedFeet = feet;
                return;
            }
            if (l.From == null || l.From != boardedDeck) return;
            var d = boardedDeck;
            boardedDeck = null;
            if (T - boardedAt > 2.0 || Flat(feet - boardedFeet).magnitude > 1.2f) return;
            if (!deckRides.TryGetValue(d, out var at)) deckRides[d] = at = new List<double>(4);
            at.RemoveAll(x => T - x > 25.0);
            at.Add(T);
            if (at.Count < 3) return;
            at.Clear();
            deckOff[d] = T + 20.0;
            DeckLoops++;
            world.Line("way_deck_loop")?.S("bot", name).I("sec", section).S("deck", d.M != null ? d.M.Name : "?").V("pos", feet).End();
        }

        // (Price: a change onto a deck this bot keeps boarding and leaving)
        float DeckLoopPrice(WayMap.Deck to) => to != null && deckOff.TryGetValue(to, out double until) && now < until ? 6f : 0f;
    }
}
