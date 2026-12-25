using System;
using UnityEngine;

namespace ChessFight.Gameplay
{
    // The one clock every obstacle reads. Offline it is plain scene time; in a
    // match the network layer swaps in a clock that all clients share, so every
    // player sees each obstacle in the same place without a single packet being
    // sent about it.
    //
    // R126: Authority says whether this PC is the one whose physics counts - offline
    // always, in a match only the host. Obstacles that push, throw or carry characters
    // (the imported hammers, falling pieces, vents, jump pads, conveyors) act only where
    // it is set. Before R126 they read "the clock is not shared" instead, which switched
    // them off on the host too: online they were drawn swinging and hitting, and nothing
    // happened to anyone.
    public static class ObstacleClock
    {
        static Func<double> source;

        public static double Now => source != null ? source() : Time.timeAsDouble + SceneOffset;
        public static bool Shared => source != null;
        // R1118: added to scene time while no clock is in use. The course and mini-game prefab tests' online clock (F12)
        // set it to a match's size (Steam's server time, about 1.8 billion seconds), where a time cast to float steps
        // every 128 s (PITFALLS 158), so a device that freezes and jumps online does so in single play too. Not Shared:
        // nothing waits for a match's start or its plans.
        public static double SceneOffset;

        // The prefab tests' online clock: scene time moved up to today's Unix seconds, or (off) back to scene time.
        public static void UseOnlineSize(bool on) => SceneOffset = on ? (double)DateTimeOffset.UtcNow.ToUnixTimeSeconds() : 0.0;
        // The clock in use (null: scene time), so a match link can fall back on it.
        public static Func<double> Source => source;
        // This PC simulates the characters: offline, or the host of a match.
        public static bool Authority = true;

        // null restores scene time.
        public static void Use(Func<double> clock) => source = clock;

        // R1149: how often the clock in use was set straight to another time (a match's new host: its obstacles had run a moment
        // behind). Every Obstacle goes to its new pose in one cut then, however short the jump: 0.1 s of motion swept in one
        // physics step struck whoever stood on it or beside it at twelve times its speed.
        public static int Jumps { get; private set; }
        public static void Jumped() => Jumps++;
        // The same for a body that is no Obstacle and reads the clock itself: whether it jumped since this body last asked (its
        // own count, 0 to begin with). Its step then sets the pose (body.position, body.rotation) instead of moving there.
        public static bool Cut(ref int seen)
        {
            if (seen == Jumps) return false;
            seen = Jumps;
            return true;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            source = null;
            Authority = true;
            SceneOffset = 0.0;
            Jumps = 0;
        }
    }
}
