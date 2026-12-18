using System;
using ChessFight.Network;

namespace ChessFight.Game
{
    public struct LoadingTip
    {
        public readonly string Title, Text;
        public readonly PieceKind Piece;
        public LoadingTip(string title, string text, PieceKind piece) { Title = title; Text = text; Piece = piece; }
    }

    // What the loading screen says for each game mode. Pawn Rush's lines come
    // from the Pawn Rush design document v1.0 (2026-09-28); "승격" there is still
    // "전직" until the team settles the word.
    public sealed class LoadingContent
    {
        // Title: the mode's name, big and gold. Kicker: the small line above it.
        public string Title = "", Kicker = "", Rule = "", Note = "";
        public LoadingTip[] Tips = Array.Empty<LoadingTip>();
        // The entrance screen shows the course hologram (Pawn Rush only, 10-27: the other modes keep the chessboard
        // until their own designs are settled).
        public bool CourseModel;
        // R624: Sword Fight's pick moved here from the match scene (LoadingScreenView.SwordPick.cs).
        public bool SwordPick;

        // `teamSize`: players on the larger team, for the rules that count heads.
        public static LoadingContent For(GameModeInfo mode, int teamSize)
        {
            int size = Math.Max(1, Math.Min(6, teamSize));
            // More than half the team: 2 of 2, 2 of 3, 3 of 4, 3 of 5, 4 of 6.
            int need = size / 2 + 1;
            string versus = size + " VS " + size;
            // R750: the title and the tips are shown, so they go through the string table here (Kicker, Rule and Note are
            // not on the screen any more: R607, 10-27).
            string title = mode != null ? Loc.T(mode.Name) : "";
            switch (mode != null ? mode.Key : "")
            {
                case "kingrush":
                case "pawnrush_fun":   // R1017: 폰 러쉬 개선판, the same round
                    return new LoadingContent
                    {
                        CourseModel = true,
                        Title = title,
                        Kicker = versus + " · 팀 레이스",
                        // R508: the match is a round of random sections (course 01's own tips - its plazas, pads, spin
                        // bars, rook walls and 8th-rank tower - went with it). R1009 (the user, 12-05): no course or room
                        // names - which room the goal is in changes with the sections drawn, so it is just the finish.
                        Rule = "팀원 <color=#FFC93D>" + need + "명</color>이 먼저 결승점에 서면 승리",
                        Note = "장애물 구간과 미니게임 구간은 판마다 무작위로 골라져요",
                        Tips = new[]
                        {
                            new LoadingTip("TIP · " + Loc.T("부축"), Loc.T("두 걸음으로 넘어진 팀원에게 닿으면 바로 일으켜요. 둘 다 1.5초 동안 빨라져요."), PieceKind.Pawn),
                            new LoadingTip("TIP · " + Loc.T("과반 승리"), Loc.F("1등 혼자로는 못 이겨요. 우리 팀 {0}명이 먼저 결승점에 서야 해요.", need), PieceKind.Rook),
                            new LoadingTip("TIP · " + Loc.T("무작위 구간"), Loc.T("판마다 장애물 구간과 미니게임이 새로 골라져요. 한 판의 구성은 모두에게 똑같아요."), PieceKind.Bishop),
                            // 10-25 (승규 님: more tips useful to players), from course 01 v0.4
                            new LoadingTip("TIP · " + Loc.T("벽타기"), Loc.T("줄눈이 보이는 돌 블록 벽은 오를 수 있어요. 매끈한 벽은 못 올라가요."), PieceKind.Rook),
                            new LoadingTip("TIP · " + Loc.T("미니게임"), Loc.T("팀 문은 우리 팀 미니게임을 끝내야 열려요. 여럿이 같이 하면 훨씬 빨라요."), PieceKind.Bishop),
                            new LoadingTip("TIP · " + Loc.T("방해"), Loc.T("상대 팀 스테이션에 들어가 밀고 막을 수 있어요. 대신 그동안 우리 팀 일은 못 해요."), PieceKind.Knight),
                            new LoadingTip("TIP · " + Loc.T("체크포인트"), Loc.T("떨어지면 마지막으로 지난 체크포인트에서 다시 시작해요. 낭떠러지 옆에선 침착하게."), PieceKind.Pawn)
                        }
                    };
                case "swordfight":
                    return new LoadingContent
                    {
                        Title = title,
                        SwordPick = true,
                        // R640 (승규 님): no steal any more and no subtitle in its place; a fall brings the same piece back.
                        Kicker = versus,
                        // R1025 (LOCKED, HANDOFF §4 rule 16): the user's fixed Sword Fight (SwordVariant.Final) - four
                        // minutes, more falls wins; the charged cut, the hits that slow getting up, the gauge's ultimate.
                        Rule = "상대를 판 밖으로 떨어뜨리면 1점 · 4분 동안 더 많이 떨어뜨린 팀 승리",
                        Note = "시작할 때 기물을 고르고, 떨어져도 그 기물로 돌아와요",
                        Tips = new[]
                        {
                            new LoadingTip("TIP · " + Loc.T("스킬"), Loc.T("F는 기물 스킬(F로 조준, 한 번 더 F로 발동, 클릭은 취소), E는 떨어질 때 쓰는 가장자리 스킬이에요."), PieceKind.Knight),
                            new LoadingTip("TIP · " + Loc.T("모아 베기"), Loc.T("우클릭을 꾹 누르고 있으면 칼에 힘을 모아요. 놓으면 더 세게 베어 멀리 날려요."), PieceKind.Rook),
                            new LoadingTip("TIP · " + Loc.T("궁극기"), Loc.T("싸울수록 궁극기 게이지가 차요. 가득 차면 Q로 써요."), PieceKind.Queen),
                            new LoadingTip("TIP · " + Loc.T("쌓이는 피해"), Loc.T("많이 맞을수록 넘어졌을 때 늦게 일어나요. 떨어지면 다시 처음부터예요."), PieceKind.Bishop),
                            new LoadingTip("TIP · " + Loc.T("판 축소"), Loc.T("2분부터 30초마다 유령 기물이 칸을 지워요. 빛나는 칸에서 피하세요."), PieceKind.Rook)
                        }
                    };
                default:
                    return new LoadingContent
                    {
                        Title = title,
                        Kicker = mode != null ? mode.Tagline : "",
                        Rule = mode != null ? mode.Summary : ""
                    };
            }
        }
    }
}
