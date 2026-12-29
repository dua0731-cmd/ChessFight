using System;
using UnityEngine;

namespace ChessFight.PawnRush
{
    // R1192 (the user, 12-26: "복도 바닥에 카펫길이라던가, 벽의 재질이나 색같은 것들도 자연스럽게 다음 코스로 이어져야 해. 모든 맵을
    // 통일하라는 얘기는 아니고, 미니게임 통과 후 나오는 통로가 초반, 중반 사이, 중반, 후반 사이를 잇는 자연스러운 구간이 되어야
    // 한다는거야"): the pictures of the corridor behind a mini-game that stands in a section's court (SectionCourt).
    //
    // Until then that corridor was one of a few fixed halls, and everything changed on one line at either end of it. Now it
    // begins as the court one comes out of and ends as the course one goes into, one thing changing at a step:
    //   over against the teams' doors   the next course's colours and emblem, the first thing one sees of it
    //   the round carpet before them    the two teams' runner ends in it, the next course's begins and goes on into the course
    //   the first bay                   the court's stone, floor and beams
    //   the second                      the two floors as a chessboard; the next course's wainscot and one of its things in the
    //                                   court's wall
    //   the third                       the next course's piers, walls, ceiling and floor, as its first room has them
    // Each half is a model of its own that ends on the same lines (the pieces of the court's layout with `passage` 1, and a
    // folder P.._.. of its own for each course), so any of the five courts goes with any course behind it.
    //
    // The corridor's bodies are SectionCorridor's, the same under every look; only the king's cabinet, whose vestibule is 7 m
    // wide where the corridor is 12, adds the wall beside its door. The frame here is the court's (SectionCourtKit), in which
    // the corridor is z 36 to 46.
    public static class SectionPassage
    {
        public static bool Enabled = true;

        public const string HolderName = "Passage";
        const float From = SectionCourt.Depth, Board = 39.35f, Next = 42.45f;    // palace_front.py BOARD0, BOARD1

        // The passage into each course, by the course's id.
        static readonly string[,] Ways =
        {
            { GrandStairHall.Id, "P21_StairHall" },
            { RoyalClockTowerSection.Id, "P22_ClockTower" },
            { GrandBanquetHallSection.Id, "P24_Banquet" },
            { RoyalKitchenSection.Id, "P25_Kitchen" },
            { PortraitGallerySection.Id, "P26_Gallery" },
            { WarRoomSection.Id, "P3W_WarRoom" },
            { RoyalLibrarySection.Id, "P31_Library" },
            { RoyalObservatorySection.Id, "P32_Observatory" },
            { RoyalVaultSection.Id, "P33_Vault" },
            { RoyalWardrobeSection.Id, "P34_Wardrobe" },
            { KingsCabinetSection.Id, "P35_Cabinet" },
            { RoyalChapelSection.Id, "P36_Chapel" },
        };

        public static string Into(PawnRushSection course)
        {
            if (course != null)
                for (int i = 0; i < Ways.GetLength(0); i++)
                    if (string.Equals(Ways[i, 0], course.Id, StringComparison.Ordinal)) return Ways[i, 1];
            return null;
        }

        // Dresses `corridor` (its entry on `before`'s exit) where `before` is a mini-game in a court and there is a passage into
        // `after`; false: the corridor keeps its own look.
        public static bool Dress(Transform corridor, PawnRushSection before, PawnRushSection after)
        {
            if (!Enabled || corridor == null || before == null || !before.TryGetComponent<SectionCourtDock>(out var dock)) return false;
            var court = dock.Layout;
            string into = Into(after);
            var course = into != null ? SectionCourtKit.Load(into) : null;
            if (court == null || course == null || !Array.Exists(court.pieces, piece => piece != null && piece.passage == 1)) return false;
            var root = SectionCourtKit.Group(corridor, HolderName, new Vector3(0f, 0f, -From));
            var here = SectionCourtKit.Group(root, "From " + court.id);
            var slots = SectionCourtKit.SlotMap(court);
            foreach (var piece in court.pieces)
                if (piece != null && piece.passage == 1) SectionCourtKit.Put(here, piece, slots);
            SectionCourtKit.Lamps(here, court, true);
            // R1203: the grand stair hall's picture has a south wall with windows beside the passage, before the way in. Past it the
            // palace would stand in the hall: its other side, which is made for an open course (2-2), hid that wall and its windows.
            float end = after.Id == GrandStairHall.Id ? From + SectionCorridor.Length - GrandStairHallPicture.Before : 0f;
            if (end > 0f)
                foreach (var part in here.GetComponentsInChildren<MeshFilter>(true)) MeshCutBack.To(part, root, end);
            var there = SectionCourtKit.Group(root, "Into " + course.id);
            SectionCourtKit.Pictures(there, course, (char)0);
            SectionCourtKit.Lamps(there, course);
            // A course whose own doorway is narrower than the corridor (the king's cabinet): the wall beside it is a body too.
            if (course.bodies.Length > 0) SectionCourtKit.Bodies(there, course, (char)0);
            SectionCourtFloor.Passage(root, court.floor, course.floor, SectionCorridor.Half, From, Board, Next, From + SectionCorridor.Length);
            // The follow camera stops at what stands proud of the corridor's walls here (piers, arches, the emblems), as it does
            // at a course's own models.
            root.gameObject.AddComponent<CameraShells>();
            dock.GoOn(end);
            return true;
        }
    }
}
