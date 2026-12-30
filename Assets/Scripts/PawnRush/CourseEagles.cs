using System.Collections.Generic;
using ChessFight.Gameplay;
using ChessFight.Network;
using UnityEngine;

namespace ChessFight.PawnRush
{
    // R1131 (the user 12-21: "쉬운길 코스 대신, 장애물 구간 스킵 시스템으로서 독수리 ... 가 날아와 다리를 잡으면 독수리가
    // 해당 장애물 구간 끝까지 코스를 따라 자동으로 데려다주는 시스템을 만드려고 해"): the obstacle section's relief now sends
    // eagles instead of opening its easy way (SectionRelief.EasyWays stays false; the obstacles that strike pawns still go
    // off, as since R703). Every PC starts them for itself when it gives the relief and plans the same ways; since 12-22
    // each pawn gets its own eagle, which the PC that simulates the characters decides (CourseEagleFlights) and the host
    // sends to the others in the course state (Write, Read: PawnRushNetState eagles, by the section's place in the round).
    // Docs/PawnRush/PAWN_RUSH_COURSE_EAGLE.md.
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
            if (Application.isPlaying) section.gameObject.AddComponent<CourseEaglePrompt>().Set(flights);   // R1234
            return flights;
        }

        /// <summary>R1131 (7): the relief is SectionRelief.WarnSeconds away (its notice): the section's drawn models are made
        /// into the eagles' walls from now on (CourseEagleWalls), so the ways can be planned as soon as it is given.</summary>
        public static void Prepare(PawnRushSection section)
        {
            if (!On || section == null || !Application.isPlaying || SectionRelief.Given(section)) return;
            CourseEagleWalls.For(section);
        }

        /// <summary>(The host.) The round's eagles into the course state, each by its section's place in the round.</summary>
        public static void Write(IReadOnlyList<PawnRushSection> sections, PawnRushNetState state)
        {
            state.EagleCount = 0;
            if (sections == null) return;
            for (int slot = 0; slot < sections.Count && slot < 255; slot++)
                if (sections[slot] != null && sections[slot].TryGetComponent(out CourseEagleFlights flights)) flights.Write(slot, state);
        }

        /// <summary>(Another PC.) The host's eagles, to each section (one still planning its ways hears them in a later state
        /// - every state carries them all).</summary>
        public static void Read(IReadOnlyList<PawnRushSection> sections, PawnRushNetState state)
        {
            if (sections == null) return;
            for (int slot = 0; slot < sections.Count && slot < 255; slot++)
            {
                var section = sections[slot];
                if (section == null) continue;
                // R1138: eagles there, so the host has given its relief: given here at once as well. A PC that had come back into
                // the match (or a spectator come late) first counted the notice's 5 s from its own first look, its obstacles
                // still going and no eagle drawn, while the host's was over the pawn and could be taken.
                if (On && !SectionRelief.Given(section) && Named(slot, state)) SectionRelief.Apply(section);
                if (section.TryGetComponent(out CourseEagleFlights flights)) flights.Heard(slot, state);
            }
        }

        static bool Named(int slot, PawnRushNetState state)
        {
            for (int k = 0; k < state.EagleCount && k < PawnRushNetState.MaxEagles; k++)
                if (state.EagleSlot[k] == slot) return true;
            return false;
        }
    }
}
