using ChessFight.Gameplay;
using UnityEngine;

namespace ChessFight.PawnRush
{
    // R1131 (the user 12-21: "쉬운길 코스 대신, 장애물 구간 스킵 시스템으로서 독수리 ... 가 날아와 다리를 잡으면 독수리가
    // 해당 장애물 구간 끝까지 코스를 따라 자동으로 데려다주는 시스템을 만드려고 해"): the obstacle section's relief now sends
    // eagles instead of opening its easy way (SectionRelief.EasyWays stays false; the obstacles that strike pawns still go
    // off, as since R703). Every PC starts them for itself when it gives the relief, at the shared clock's time, so they
    // fly alike everywhere (CourseEagleFlights). Docs/PawnRush/PAWN_RUSH_COURSE_EAGLE.md.
    public static class CourseEagles
    {
        /// <summary>The relief sends eagles (false: none - the easy ways alone, as before R1131).</summary>
        public static bool On = true;

        /// <summary>The section's eagles from now on (once). atOnce: plan the ways in this frame (the editor check).</summary>
        public static CourseEagleFlights Begin(PawnRushSection section, bool atOnce = false)
        {
            if (!On || section == null || !Application.isPlaying && !atOnce) return null;
            if (section.TryGetComponent(out CourseEagleFlights already)) return already;
            // The library's headquarters doors open for the pawns in their doorway; a pawn carried over it may not be
            // seen, and the planned way goes through them: held open (PC check 4, 12-21).
            foreach (var door in section.GetComponentsInChildren<ChessFight.ProtectKing.HeadquartersPrivacyDoor>(true)) door.HoldOpen();
            var flights = section.gameObject.AddComponent<CourseEagleFlights>();
            flights.Begin(section, ObstacleClock.Now, atOnce);
            return flights;
        }
    }
}
