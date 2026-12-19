using System.Collections.Generic;
using ChessFight.Gameplay;
using ChessFight.RagdollLab;
using UnityEngine;

namespace ChessFight.BotPlay
{
    // Riding something that carries a handhold (a grab-only part of it: the banquet queen's collar): held while the ride
    // lasts, as people ride it - a turning floor throws off whoever only stands on it - and let go of in time to get to the
    // edge and off.
    public sealed partial class WayPilot
    {
        readonly Dictionary<BotEyes.Mover, Collider[]> holdsOf = new Dictionary<BotEyes.Mover, Collider[]>();
        public int Holds;
        bool holding;
        // (let go this long before the run to the edge starts)
        const double LetGoBefore = .6;

        Collider[] HoldsOf(BotEyes.Mover m)
        {
            if (holdsOf.TryGetValue(m, out var h)) return h;
            var list = new List<Collider>();
            if (m.Root != null)
                foreach (var c in m.Root.GetComponentsInChildren<Collider>())
                    if (c.enabled && !c.isTrigger && GrabOnlySurface.Marks(c)) list.Add(c);
            h = list.ToArray();
            holdsOf[m] = h;
            return h;
        }

        // True while it holds on, or reaches for the hold; false: nothing to hold here, or time to let go (`go`: when the run
        // to the edge starts).
        bool HoldOn(ref PawnInput input, RagdollPawn pawn, double T, double go)
        {
            if (deck == null || go - T < LetGoBefore) { holding = false; return false; }
            var hs = HoldsOf(deck.M);
            if (hs.Length == 0) return false;
            var chest = hips + Vector3.up * .25f;
            Collider best = null;
            var at = Vector3.zero;
            float bd = 1.3f;
            foreach (var c in hs)
            {
                if (c == null || !c.enabled) continue;
                var p = c.ClosestPoint(chest);
                float d = Flat(p - hips).magnitude;
                if (d < bd && Mathf.Abs(p.y - chest.y) < 1f) { bd = d; best = c; at = p; }
            }
            if (best == null) return false;
            bool held = false;
            for (int i = 0; i < 2; i++)
            {
                var hand = i == 0 ? pawn.handL : pawn.handR;
                if (hand != null && hand.IsHolding && hand.HeldCollider == best) held = true;
            }
            var dir = Flat(at - hips);
            dir = dir.sqrMagnitude > 1e-4f ? dir.normalized : Flat(pawn.Facing).normalized;
            Intent = "잡고 타기";
            input.aim = dir;
            input.grab = true;
            input.move = held ? Vector3.zero : dir * (bd > .45f ? .5f : .2f);
            if (held && !holding)
            {
                holding = true;
                Holds++;
                world.Line("way_hold")?.S("bot", name).I("sec", section).S("on", deck.M.Name).S("what", best.name).F("reach_m", bd, "0.##").V("pos", feet).End();
            }
            return true;
        }
    }
}
