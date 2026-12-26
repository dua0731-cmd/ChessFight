using System.Collections.Generic;
using ChessFight.Gameplay;
using ChessFight.Network;
using UnityEngine;

namespace ChessFight.RagdollLab
{
    // A practice bot builds a snowman (R1159 ②; user 12-25: "너 알아서 더 재밌게 해줘"). Now and then one of them with nothing else to
    // do goes to the snow, heaps up a big ball and rolls it until it is large, rolls a smaller one against it, often a third, and
    // hops about before what it has made. It has a player's own hands for that (SnowHands, YardSnow.Big.cs): whoever watches it
    // sees how it is done. One builds at a time, and none while a few of them stand about already. Hit by a snowball or chased by
    // an eagle it leaves off, and goes on with what is there when it can; and whoever breaks what it made has it to deal with
    // (PracticeYardBots.Snow.cs: it throws at them).
    public sealed partial class PracticeYardBots
    {
        // After the yard has opened, after the last one, and how long one may take (s); how long it is pleased with it.
        const float BuildFirst = 12f, BuildAgain = 40f, BuildFor = 60f, PleasedFor = 2.8f;
        // So many big balls and snowmen about, and no bot makes another; the bottom one is rolled to this size (m), the next
        // ones to so much of the one they go on, neither for longer than so (s).
        const int EnoughOfThem = 3;
        const float BottomSize = 0.42f, NextShare = 0.8f, RollFor = 8f;
        // How far (m) from the skin of the big ones that are there another is begun, and the way of a rolled one leads past them.
        const float BeginApart = 1.2f, PassApart = 0.9f;

        Bot builder;
        float buildAt = -1f, buildUntil, legUntil, growUntil, pleasedUntil, hopAt, keyFrom = -1f;
        int wanted;
        ushort work;                 // the ball at the bottom of what it builds; 0: there is none yet
        bool hasLeg;
        Vector3 leg;                 // where it goes, or rolls one to
        readonly List<BigNet> seen = new List<BigNet>();
        Bot maker;                   // who made the last one that was finished, and which that is
        ushort masterpiece;

        /// <summary>Whether the bots build snowmen of their own accord (the check and the film have them do it when they want it).</summary>
        public bool BuildSnowmen { get; set; } = true;
        /// <summary>Snowmen the bots have finished (for the check).</summary>
        public int Built { get; private set; }

        /// <summary>Whether this is a bot building a snowman just now (YardSnow: its hands may go on from a ball to a big one); not
        /// while it has a ball to throw at somebody.</summary>
        public bool Builds(RagdollPawn pawn) => builder != null && builder.driver != null && builder.driver.Pawn == pawn && builder.grudge.owes <= 0;

        /// <summary>For the check: balls bot i still owes somebody.</summary>
        public int OwesForTest(int i) => this[i] != null ? bots[i].grudge.owes : 0;

        /// <summary>For the check and the film: bot i begins one now, of so many balls (0: whoever is at one leaves off for good).</summary>
        public void BuildForTest(int i, int balls)
        {
            if (this[i] == null) return;
            EndBuild(Time.time);
            if (balls > 0) Begin(bots[i], balls, Time.time);
        }

        void Begin(Bot bot, int balls, float now)
        {
            builder = bot;
            wanted = balls;
            work = 0;
            hasLeg = false;
            growUntil = pleasedUntil = 0f;
            buildUntil = now + BuildFor;
        }

        void EndBuild(float now)
        {
            builder = null;
            work = 0;
            buildAt = now + BuildAgain;
        }

        // Every frame, before the bots think: one that is gone, or never comes to an end, makes way for another.
        void WatchBuilder(float now)
        {
            if (builder != null && (now > buildUntil + 1f || builder.root == null || !builder.root.activeSelf)) EndBuild(now);
        }

        // The next thing to do about it (false: this bot builds nothing).
        bool Build(Bot bot, RagdollPawn pawn, Vector3 hips, float now, ref CharacterCommand command, ref Vector3 move)
        {
            var snow = course != null ? course.Snow : null;
            if (snow == null || pawn.Snow == null) return false;
            if (builder == null && BuildSnowmen)
            {
                if (buildAt < 0f) buildAt = now + BuildFirst;
                if (now >= buildAt && pawn.Grounded && pawn.Snow.Hands.Phase == SnowPhase.Empty)
                {
                    buildAt = now + 1.5f;
                    if (snow.Bigs < EnoughOfThem && NearestSnow(hips, out Vector3 there) && Flat(there - hips).magnitude < 16f) Begin(bot, rng.NextDouble() < 0.6 ? 3 : 2, now);
                }
            }
            if (builder != bot) return false;
            if (now > buildUntil) { EndBuild(now); return false; }

            snow.CaptureBigs(seen);
            int low = Seen(work);
            if (work != 0 && low < 0)
            {
                // It went up on the one it was pushed against with; or somebody broke it, and it is begun anew.
                low = seen.FindIndex(b => b.count > 1 && b.last == work);
                work = low >= 0 ? seen[low].id : (ushort)0;
            }
            if (low >= 0 && seen[low].count >= wanted)
            {
                // Done: a step back from it, and a hop or two for joy.
                if (pleasedUntil <= 0f)
                {
                    pleasedUntil = now + PleasedFor;
                    hopAt = now + 0.7f;
                    Built++;
                    maker = bot;
                    masterpiece = work;
                }
                if (now > pleasedUntil) { EndBuild(now); return false; }
                Vector3 to = Flat(seen[low].at - hips);
                Watch(pawn, to);
                if (to.magnitude < seen[low].r0 + 0.75f) move = -to.normalized * WalkInput;
                if (now >= hopAt && pawn.Grounded) { command.Jump = true; hopAt = now + 0.8f; }
                return true;
            }

            switch (pawn.Snow.Hands.Phase)
            {
                case SnowPhase.Empty:
                    growUntil = 0f;
                    if (YardSnow.OnSnow(pawn) && Away(hips, hips + pawn.Facing * 0.6f, BeginApart, 0))
                    {
                        // Held on from here: a ball, a big one, and off with it. (Up for a moment if nothing comes of it: that
                        // press may be one the hands have done with.)
                        hasLeg = false;
                        if (keyFrom < 0f || now - keyFrom > 0.6f) keyFrom = now;
                        pawn.Snow.Key = now - keyFrom < 0.45f;
                        return true;
                    }
                    keyFrom = -1f;
                    move = Go(pawn, hips, 0, now) * JogInput;
                    return true;
                case SnowPhase.Packing:
                case SnowPhase.Heaping:
                    keyFrom = -1f;
                    pawn.Snow.Key = true;
                    return true;
                case SnowPhase.Rolling:
                    ushort rolled = snow.RolledBy(pawn);
                    int k = Seen(rolled);
                    pawn.Snow.Key = true;
                    if (k < 0) return true;   // its hands are on the way to it
                    if (growUntil <= 0f) growUntil = now + RollFor;
                    bool bottom = low < 0 || rolled == work;
                    // (The next ones as large as they should be when they get there: the way to it is over snow too.)
                    float size = bottom ? seen[k].r0 : SnowRules.Grown(seen[k].r0, Flat(seen[low].at - seen[k].at).magnitude - seen[low].r0);
                    if (size >= (bottom ? BottomSize : (seen[low].count > 1 ? seen[low].r1 : seen[low].r0) * NextShare) || now > growUntil)
                    {
                        if (!bottom) { move = Flat(seen[low].at - hips).normalized * JogInput; return true; }   // up with it
                        work = rolled;
                        pawn.Snow.Key = false;   // that one stays here
                        hasLeg = false;
                        return true;
                    }
                    move = Go(pawn, hips, rolled, now) * JogInput;
                    return true;
                case SnowPhase.Ball:
                    pawn.Snow.Hands.Drop();   // disturbed on the way to a big one: from the start
                    return true;
                default:
                    return true;
            }
        }

        int Seen(ushort id) => id == 0 ? -1 : seen.FindIndex(b => b.id == id);

        // On its way over the snow, from one spot of it to the next.
        Vector3 Go(RagdollPawn pawn, Vector3 hips, ushort rolled, float now)
        {
            if (!hasLeg || now > legUntil || Flat(leg - hips).magnitude < 0.6f)
            {
                legUntil = now + 5f;
                hasLeg = NextSpot(hips, pawn.Facing, rolled, out leg) || (rolled == 0 && NearestSnow(hips, out leg));
            }
            return hasLeg ? Flat(leg - hips).normalized : pawn.Facing;
        }

        // A spot on the snow a few metres on that it can walk straight to, past the big ones, rather ahead of it than behind.
        bool NextSpot(Vector3 from, Vector3 front, ushort rolled, out Vector3 spot)
        {
            var spots = SnowSpots();
            spot = from;
            float best = 0f;
            for (int tries = 0; tries < 16 && spots.Count > 0; tries++)
            {
                var at = spots[rng.Next(spots.Count)];
                at.y = from.y;
                Vector3 to = Flat(at - from);
                float far = to.magnitude;
                if (far < 1.6f || far > 7f || !Away(from, at, PassApart, rolled)) continue;
                float score = Mathf.Min(far, 4f) + 1.5f * Vector3.Dot(to / far, front) + Range(1.6f, 2.4f);
                if (score <= best || !Walkable(from, at)) continue;
                best = score;
                spot = at;
            }
            return best > 0f;
        }

        // The way from one point to another keeps so far off the skins of the big ones (but the one it rolls).
        bool Away(Vector3 from, Vector3 to, float apart, ushort rolled)
        {
            Vector3 way = Flat(to - from);
            foreach (var b in seen)
            {
                if (b.id == rolled) continue;
                Vector3 off = Flat(b.at - from);
                float along = way.sqrMagnitude > 1e-4f ? Mathf.Clamp01(Vector3.Dot(off, way) / way.sqrMagnitude) : 0f;
                if ((off - way * along).magnitude < b.r0 + apart) return false;
            }
            return true;
        }

        /// <summary>Somebody broke a snowman, or knocked its head off (YardSnow, on the PC that simulates the yard): if it was a bot's,
        /// that one minds.</summary>
        public void Broke(ushort id, RagdollPawn by)
        {
            var whose = id == work && builder != null ? builder : id == masterpiece ? maker : null;
            if (whose == null || by == null || whose.driver == null || whose.driver.Pawn == by) return;
            whose.grudge.foe = by;
            whose.grudge.until = Time.time + GrudgeFor;
            whose.grudge.owes = Mathf.Max(whose.grudge.owes, 2);
        }
    }
}
