using System;
using ChessFight.Gameplay;
using UnityEngine;
using T = ChessFight.PawnRush.RoyalMenagerieTimes;

namespace ChessFight.PawnRush
{
    // ⑥ An orangutan on a PC that only draws the characters, led by the host's word (MenagerieNet, 12-26): each of its moves is the
    // host's, begun when the host's began - its hand goes with the people in it, who are the host's.
    public sealed partial class OrangutanBody
    {
        struct Word
        {
            public Does does;
            public T.OrangMove move;
            public int serving, at;
            public double since;
            public float from, pace;
        }

        // (a move may begin a Beat after it is said); an ended move waits this long for the host's next before this PC goes on alone
        const double Early = .2, WaitFor = .2;
        readonly MenagerieWords<Word> words = new MenagerieWords<Word>();
        bool led;

        public bool Led => led;

        internal bool OnTheMove => false;

        internal double ChangedAt(double now) => count > 0 ? legs[0].Seen : double.NegativeInfinity;

        internal void Say(ref MenagerieBits b, double now)
        {
            var leg = count > 0 ? legs[0] : new Leg { Since = now, Pace = 1f };
            b.Put((int)leg.Does, 3);
            b.Put(serving + 1, 2);
            b.Put((int)leg.Move, 5);
            b.Put(leg.At, 2);
            b.Ago(now - leg.Since + Early, 500, 12);
            b.Span(leg.From, 0f, 8f, 8);
            b.Span(leg.Pace, .7f, 1.4f, 6);
        }

        internal void Hear(ref MenagerieBits b, double at)
        {
            var w = new Word();
            w.does = (Does)Mathf.Min(b.Get(3), (int)Does.Back);
            w.serving = Mathf.Min(b.Get(2) - 1, 1);
            w.move = (T.OrangMove)Mathf.Min(b.Get(5), T.OrangFor.Length - 1);
            w.at = b.Get(2);
            w.since = at - b.Ago(500, 12, out _) + Early;
            w.from = b.Span(0f, 8f, 8);
            w.pace = b.Span(.7f, 1.4f, 6);
            if (Mathf.Abs(w.pace - 1f) < .007f) w.pace = 1f;
            if (w.from < .017f) w.from = 0f;
            words.Add(at, w);
        }

        // Led by the host's word: true while it is, its moves the host's.
        bool Follows(double now)
        {
            led = words.Led(now);
            if (!led) return false;
            if (words.Take(now, out _, out var w)) Heed(w, now);
            if (now >= legs[0].Ends + WaitFor) Next(legs[0].Ends);
            return true;
        }

        void Heed(in Word w, double now)
        {
            var leg = legs[0];
            if (w.move == leg.Move && w.does == leg.Does && Math.Abs(w.since - leg.Since) < .05 && Mathf.Abs(w.from - leg.From) < .05f) return;
            if ((w.does == Does.Come || w.does == Does.Carry || w.does == Does.Miss) && w.serving < 0) return;

            // out of a trip of its own the host's hand never made
            if (leg.Does == Does.Carry && w.since < leg.Ends - .1) hands[serving].CallOff();
            if (leg.Does == Does.Carry || leg.Does == Does.Miss)
            {
                wrongLast = leg.Does == Does.Carry && !hands[serving].Right;
                free = w.since;
                picks = 0;
            }
            else if (leg.Does == Does.Back) wrongLast = false;

            bool ended = now >= leg.Ends - .03 && now - w.since < .1;
            var over = ended ? Over.None : w.from > 0f ? Over.Rise : w.does == Does.Come ? (leg.Does == Does.Come ? Over.Swap : Over.Come) : Over.Late;
            if (w.does == Does.Come || w.does == Does.Carry || w.does == Does.Miss) serving = w.serving;
            if (w.does == Does.Carry)
            {
                Trips++;
                hands[serving].Begin(w.since, T.WayOf(orang, hands[serving].Right));
            }
            else if (w.does == Does.Miss) Misses++;
            else if (w.does == Does.Back) Returns++;
            else if (w.does == Does.Act) Picked(w.move);
            Push(w.does, w.move, w.since, w.at, over, w.from, w.pace, now);
        }
    }
}
