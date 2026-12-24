using System;
using ChessFight.Network;
using UnityEngine;

namespace ChessFight.Game
{
    // The transport is optional. All received values are cosmetic, never gameplay input.
    public static class CourtSignals
    {
        // A packet: the look (CourtInventory.LookBits), over it the last spray shown (its number + 1), over that how many there were.
        const int SprayAt = CourtInventory.LookBits, SerialAt = SprayAt + 6;
        public static Func<ulong, long> ReadPeer;
        static long pulse;
        static int serial;
        public static long Local => (uint)CourtCloset.Look | pulse;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Reset()
        {
            ReadPeer = null;
            serial = 0;
            pulse = 0;
        }

        public static void Send(int id)
        {
            if (CourtInventory.Kind(id) != CourtInventory.Spray || !CourtCloset.Worn(id)) return;
            serial = (serial % 2047) + 1;
            pulse = (long)serial << SerialAt | (long)(id + 1) << SprayAt;
        }

        public static int LookOf(long packet) => packet <= 0 ? 0 : (int)(packet & ((1L << SprayAt) - 1));
        /// <summary>Changes with every spray shown.</summary>
        public static long PulseOf(long packet) => packet <= 0 ? 0 : packet >> SprayAt;

        public static int SprayOf(long packet)
        {
            if (packet < 1L << SerialAt) return -1;
            int id = (int)(packet >> SprayAt & 63) - 1;
            return CourtInventory.Kind(id) == CourtInventory.Spray && CourtInventory.Choice(LookOf(packet), CourtInventory.Spray) == id ? id : -1;
        }
    }
}
