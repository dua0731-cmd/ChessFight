using System.Collections.Generic;
using ChessFight.Gameplay;
using ChessFight.Network;
using UnityEngine;
using L = ChessFight.RagdollLab.PracticeYardLayout;

namespace ChessFight.RagdollLab
{
    // The practice bots in the snowball fight (R1159, YardSnow): one that is hit bears a grudge for a while. It goes to the
    // nearest snow, packs a ball like a player (the same hands, SnowHands), turns to whoever hit it, comes near enough, draws
    // its arm back so that it can be seen coming, and throws - a little ahead of somebody running, and not very well. One ball
    // or two for each it took, never with a stone in it, and never of its own accord: a player who does not throw is left alone.
    public sealed partial class PracticeYardBots
    {
        const float GrudgeFor = 16f, ThrowRange = 10f, SpotEvery = 0.6f;
        const int MostOwed = 3;

        sealed class Grudge
        {
            public RagdollPawn foe;
            public int owes;
            public float until, throwAt = -1f, askAt, letGoAt = -1f;   // letGoAt: until when it holds its arm back
            public float thrownAt = -1f;   // its last throw: the hands need a physics step or two to follow the button
            public Vector3 off;            // by how much it misses the middle of whom it aims at
            public Vector3 spot;
            public bool found;
        }

        List<Vector3> snowSpots;

        /// <summary>Balls the bots have thrown back (for the check).</summary>
        public int ThrownBack { get; private set; }

        /// <summary>A snowball of `by`'s has hit this bot (YardSnow, on the PC that simulates the yard).</summary>
        public void HitBySnow(RagdollPawn pawn, RagdollPawn by)
        {
            if (by == null || by == pawn) return;
            for (int i = 0; i < bots.Length; i++)
            {
                if (this[i] != pawn) continue;
                bool own = false;
                for (int k = 0; k < bots.Length; k++) own |= this[k] == by;
                if (own && rng.NextDouble() < 0.6) return;   // among themselves it soon dies down
                var g = bots[i].grudge;
                g.foe = by;
                g.until = Time.time + GrudgeFor;
                g.owes = Mathf.Min(MostOwed, g.owes + (rng.NextDouble() < 0.4 ? 2 : 1));
                return;
            }
        }

        // The next thing to do about it (false: there is nothing).
        bool ThrowBack(Bot bot, RagdollPawn pawn, Vector3 hips, float now, ref CharacterCommand command, ref Vector3 move)
        {
            var g = bot.grudge;
            if (now - g.thrownAt < 0.3f) return true;
            if (g.owes <= 0)
            {
                // Over it with a ball still in its hands: that falls apart, it does not walk about with it.
                if (pawn.Snow != null && (pawn.Snow.Hands.Phase == SnowPhase.Ball || pawn.Snow.Hands.Phase == SnowPhase.Aiming)) pawn.Snow.Hands.Drop();
                return false;
            }
            var seat = course != null ? course.SeatOf(g.foe) : null;
            if (pawn.Snow == null || g.foe == null || g.foe.Hips == null || !g.foe.isActiveAndEnabled || now > g.until || (seat != null && (seat.Mounted || seat.Safe)))
            {
                g.owes = 0;
                g.foe = null;
                return false;
            }
            Vector3 toFoe = Flat(g.foe.Hips.position - hips);
            float d = toFoe.magnitude;
            switch (pawn.Snow.Hands.Phase)
            {
                case SnowPhase.Empty:
                case SnowPhase.Packing:
                    g.throwAt = -1f;
                    if (YardSnow.OnSnow(pawn))
                    {
                        Watch(pawn, toFoe);
                        pawn.Snow.Key = pawn.Snow.Hands.Phase == SnowPhase.Empty;   // one click: held on it would hide a stone
                        g.found = false;
                        return true;
                    }
                    if (now >= g.askAt)
                    {
                        g.askAt = now + SpotEvery;
                        g.found = NearestSnow(hips, out g.spot);
                    }
                    if (!g.found) return false;   // none to walk straight to from here: on with its own walk
                    move = Flat(g.spot - hips).normalized * JogInput;
                    return true;
                case SnowPhase.Ball:
                    if (g.throwAt < 0f) g.throwAt = now + Range(0.25f, 0.8f);
                    if (d > ThrowRange)
                    {
                        move = toFoe / d * JogInput;
                        return true;
                    }
                    Watch(pawn, toFoe);
                    if (now < g.throwAt) return true;
                    if (!Clear(hips, g.foe.Hips.position))
                    {
                        // Something stands between: round it, but not for ever.
                        if (now > g.throwAt + 3f) g.owes = 0;
                        move = (Vector3.Cross(Vector3.up, toFoe).normalized + toFoe.normalized * 0.4f).normalized * JogInput;
                        return true;
                    }
                    // The arm goes back, for long enough to be seen: whoever threw at it can still get out of the way.
                    float wide = 0.1f + d * 0.05f;
                    g.off = new Vector3(Range(-wide, wide), Range(-wide, wide) * 0.6f, Range(-wide, wide));
                    g.letGoAt = now + Range(0.35f, 0.65f);
                    Aim(pawn, g, d);
                    command.ShoveHeld = true;
                    return true;
                case SnowPhase.Aiming:
                    Watch(pawn, toFoe);
                    Aim(pawn, g, d);
                    if (now < g.letGoAt) { command.ShoveHeld = true; return true; }
                    g.owes--;
                    g.thrownAt = now;
                    g.throwAt = -1f;
                    ThrownBack++;
                    return true;
                default:
                    return true;   // the arm is coming over
            }
        }

        // Where it throws: at the middle of its foe, a little ahead of it if it runs, and a little beside.
        static void Aim(RagdollPawn pawn, Grudge g, float far) =>
            pawn.Snow.Aim = g.foe.Hips.position + Vector3.up * 0.25f + Flat(g.foe.Hips.linearVelocity) * (far / L.SnowSpeed * 0.8f) + g.off;

        List<Vector3> SnowSpots()
        {
            if (snowSpots != null) return snowSpots;
            snowSpots = new List<Vector3>();
            foreach (var d in L.SnowDrifts)
                for (float x = d.x - d.z; x <= d.x + d.z; x += 1.3f)
                    for (float z = d.y - d.w; z <= d.y + d.w; z += 1.3f)
                    {
                        var at = new Vector3(x, 0f, z);
                        if (YardSnowField.Cover(x, z) > 0.7f && L.BotRoam.Contains(new Vector2(x, z)) && !Barred(at)) snowSpots.Add(at);
                    }
            return snowSpots;
        }

        // The nearest place in the drifts it can walk straight to.
        bool NearestSnow(Vector3 from, out Vector3 spot)
        {
            SnowSpots();
            spot = from;
            snowSpots.Sort((a, b) => Flat(a - from).sqrMagnitude.CompareTo(Flat(b - from).sqrMagnitude));
            for (int i = 0; i < snowSpots.Count && i < 6; i++)
            {
                var at = new Vector3(snowSpots[i].x, from.y, snowSpots[i].z);
                if (!Walkable(from, at)) continue;
                spot = at;
                return true;
            }
            return false;
        }
    }
}
