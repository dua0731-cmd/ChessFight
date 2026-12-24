using System;

namespace ChessFight.Network
{
    // R1183: how many asks from one player are taken: `burst` at once, then `perSecond`. The game itself never comes near it;
    // a changed one that sends an emote with every input (60 a second, each told reliably to everybody) or fills the chat
    // does, and what is over is dropped without a word - a line in Player.log for each would be the next flood.
    public struct AskBudget
    {
        double spent, at;

        public bool Take(double now, double burst, double perSecond)
        {
            // (A clock that went back - a new scene, a test's - starts nothing over.)
            spent = Math.Max(0, spent - Math.Max(0, now - at) * perSecond);
            at = now;
            if (spent + 1 > burst + 1e-6) return false;
            spent++;
            return true;
        }
    }
}
