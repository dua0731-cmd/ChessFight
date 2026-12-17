using System.Collections.Generic;
using UnityEngine;

namespace ChessFight.PawnRush
{
    // R1073 (user 12-10, the royal kitchen's knives: "끼면 r 키로 꼈어요? 라는 표시는 뜨게 하지 말고"): a device that holds
    // a pawn on purpose - wedged on a chopper's knife and carried up and down with it - is not the pawn being stuck in the
    // course. The match's stuck count (StuckWatch, SteamPawnRushLink.Unstuck) asks here and does not count a pawn whose
    // hips a device says it holds, so the "끼었나요?" prompt and the R key do not come up for it. Each PC asks for itself:
    // a device answers from the shared clock (where it is now), not from who the host has pinned.
    public interface IDeviceHold
    {
        bool Holds(Vector3 hips);
    }

    public static class DeviceHold
    {
        static readonly List<IDeviceHold> all = new List<IDeviceHold>();

        public static void Add(IDeviceHold device)
        {
            if (device != null && !all.Contains(device)) all.Add(device);
        }

        public static void Remove(IDeviceHold device) => all.Remove(device);

        public static bool Holds(Vector3 hips)
        {
            for (int i = all.Count - 1; i >= 0; i--)
            {
                var device = all[i];
                if (device == null || (device is Object o && o == null)) { all.RemoveAt(i); continue; }
                if (device.Holds(hips)) return true;
            }
            return false;
        }
    }
}
