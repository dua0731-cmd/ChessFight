using System;
using ChessFight.Network;
using UnityEngine;

namespace ChessFight.Game
{
    // The transport is optional. All received values are cosmetic, never gameplay input.
    public static class CourtSignals
    {
        public static Func<ulong, int> ReadPeer;
        static int pulse, serial;
        public static int Local => CourtCloset.Look | pulse;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Reset()
        {
            ReadPeer = null;
            serial = pulse = 0;
        }

        public static void Send(int id)
        {
            if (CourtInventory.Kind(id) != CourtInventory.Spray || !CourtCloset.Worn(id)) return;
            serial = (serial % 2047) + 1;
            pulse = (serial << 20) | ((id + 1) << 16);
        }

        public static int SprayOf(int packet)
        {
            if (packet < (1 << 20)) return -1;
            int id = ((packet >> 16) & 15) - 1;
            int kind = CourtInventory.Kind(id);
            return kind == CourtInventory.Spray && CourtInventory.Choice(packet & 65535, kind) == id ? id : -1;
        }
    }
}
