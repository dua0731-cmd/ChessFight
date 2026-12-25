using System;
using System.Collections.Generic;

namespace ChessFight.Network
{
    // How long the host has been silent, as the player should feel it. The host
    // sends a snapshot every 50 ms, so half a second of nothing is already ten
    // lost snapshots in a row.
    public enum LinkHealth { Ok, Unstable, Frozen, Lost }

    public static class LinkMonitor
    {
        public const float UnstableAfter = .5f, FreezeAfter = 2f, LostAfter = 12f;
        public static LinkHealth Classify(float silence) =>
            silence >= LostAfter ? LinkHealth.Lost :
            silence >= FreezeAfter ? LinkHealth.Frozen :
            silence >= UnstableAfter ? LinkHealth.Unstable : LinkHealth.Ok;
    }

    // R295: how long a client in a match scene has not heard its host. A slow PC
    // is not a lost host: the count starts at the host's first packet in the
    // scene or at the shared start (go), whichever comes first, so neither a host
    // still loading nor a client that loaded late takes the wait for silence. A
    // host that never comes is still given up on: once the scene has waited as
    // long as a client waits for the start (MatchStart.ClientGiveUp), the count
    // starts anyway.
    public sealed class HostSilence
    {
        float enteredAt, heardAt = -1;

        // The scene is up, or the host changed: nothing heard from this host yet.
        public void Enter(float now) { enteredAt = now; heardAt = -1; }

        // A packet from the host.
        public void Heard(float now) => heardAt = now;

        // The silence in seconds. `started`: the shared start time has passed.
        public float Seconds(float now, bool started)
        {
            if (heardAt < 0 && (started || now - enteredAt >= MatchStart.ClientGiveUp)) heardAt = now;
            return heardAt < 0 ? 0 : Math.Max(0, now - heardAt);
        }
    }

    // R295: whether the host a match scene's link follows has changed since it
    // last looked. Every PC starts its stream from the host over then, not only
    // the two whose roles swap: a third PC that kept the old host's numbering
    // dropped the new host's packets as old ones.
    public sealed class HostWatch
    {
        ulong host;
        bool hosting, seen;

        // The host now, and whether it is this PC: true when either differs from
        // the last look (never on the first).
        public bool Changed(ulong host, bool hosting)
        {
            bool changed = seen && (host != this.host || hosting != this.hosting);
            this.host = host; this.hosting = hosting; seen = true;
            return changed;
        }
    }

    // R1134: who is still on the last match's result, or only just back from it, in a waiting room opened again (R1048,
    // SteamSession.Again.cs). A PC going back loads its lobby in one go (NetworkRuntime.Load) and sends nothing meanwhile: one
    // that took more than three seconds over it was put out of the room. It may be silent for Seconds - from before the room
    // hears that it is back, as that word may come only after the load.
    public sealed class ReturnGrace
    {
        public const float Seconds = 12f;
        readonly HashSet<ulong> away = new HashSet<ulong>();
        readonly Dictionary<ulong, float> backAt = new Dictionary<ulong, float>();

        // At every look: whether the room has the player back on its screen.
        public void Note(ulong id, bool back, float now)
        {
            if (!back) away.Add(id);
            else if (away.Remove(id)) backAt[id] = now;
        }

        // How long the player has been silent, as the room counts it.
        public float Silence(ulong id, float silence, float now) =>
            silence < Seconds && (away.Contains(id) || backAt.TryGetValue(id, out float at) && now - at < Seconds) ? 0 : silence;

        public void Clear() { away.Clear(); backAt.Clear(); }
    }

    // Input-to-confirmation time: from sending an input to the snapshot that
    // acknowledges it. This is what a player feels, so it includes the host's
    // tick and snapshot spacing on top of the wire ping.
    public sealed class ResponseTimer
    {
        struct Pending { public uint Sequence; public double At; }
        readonly Queue<Pending> pending = new Queue<Pending>();
        public double Milliseconds { get; private set; } = -1;

        public void Sent(uint sequence, double now)
        {
            pending.Enqueue(new Pending { Sequence = sequence, At = now });
            while (pending.Count > 240) pending.Dequeue();
        }

        public void Acknowledged(uint ack, double now)
        {
            double sent = -1;
            while (pending.Count > 0 && !MotionProtocol.Newer(pending.Peek().Sequence, ack))
                sent = pending.Dequeue().At;
            if (sent < 0) return;
            double sample = (now - sent) * 1000;
            // Smoothed like TCP's RTT estimate, so one late snapshot does not flicker the number.
            Milliseconds = Milliseconds < 0 ? sample : Milliseconds + (sample - Milliseconds) / 8;
        }

        public void Clear() { pending.Clear(); Milliseconds = -1; }
    }

    // Development aid: adds delay and loss to this machine's packets in both
    // directions, so one tester can play on a bad connection. Half the extra
    // round trip is added on the way out and half on the way in.
    public struct LinkProfile
    {
        public int RoundTripMs, LossPercent;
        // R111: up to this much more one-way delay, at random per packet, so packets can
        // overtake each other (the skills' moments and presses must survive that, C5).
        public int JitterMs;
        public bool Active => RoundTripMs > 0 || LossPercent > 0 || JitterMs > 0;
        public override string ToString() => Active ? $"+{RoundTripMs}ms / 손실 {LossPercent}%" + (JitterMs > 0 ? $" / 흔들림 {JitterMs}ms" : "") : "꺼짐";
        public static readonly LinkProfile[] Presets =
        {
            new LinkProfile(),
            new LinkProfile { RoundTripMs = 100 },
            new LinkProfile { RoundTripMs = 200, LossPercent = 5 },
            new LinkProfile { RoundTripMs = 300, LossPercent = 10 },
        };
    }

    public sealed class LinkSimulator<T>
    {
        struct Entry { public double Due; public T Item; }
        readonly List<Entry> queue = new List<Entry>();
        readonly List<Entry> due = new List<Entry>();
        readonly Random random;
        public LinkProfile Profile;

        public LinkSimulator(int seed = 0) { random = seed == 0 ? new Random() : new Random(seed); }

        // False when the packet is dropped. Otherwise it waits in the queue.
        public bool Push(T item, double now)
        {
            if (Profile.LossPercent > 0 && random.Next(100) < Profile.LossPercent) return false;
            double jitter = Profile.JitterMs > 0 ? random.NextDouble() * Profile.JitterMs / 1000.0 : 0;
            queue.Add(new Entry { Due = now + Profile.RoundTripMs / 2000.0 + jitter, Item = item });
            return true;
        }

        // Due items, earliest first. Without jitter the delay is constant and that is the
        // order they were pushed in; with jitter a later packet can come out first.
        public void Release(double now, Action<T> deliver)
        {
            due.Clear();
            for (int i = 0; i < queue.Count; i++)
                if (queue[i].Due <= now) due.Add(queue[i]);
            if (due.Count == 0) return;
            queue.RemoveAll(e => e.Due <= now);
            // Stable: equal times keep the order they were pushed in.
            var ordered = new List<Entry>(due);
            for (int i = 1; i < ordered.Count; i++)
            {
                var item = ordered[i];
                int j = i - 1;
                while (j >= 0 && ordered[j].Due > item.Due) { ordered[j + 1] = ordered[j]; j--; }
                ordered[j + 1] = item;
            }
            foreach (var entry in ordered) deliver(entry.Item);
        }

        public int Count => queue.Count;
        public void Clear() => queue.Clear();
    }
}
