using System;
using ChessFight.Network;
using UnityEngine;

namespace ChessFight.Game
{
    // A piece of the game doing one of its skills for 기물 도감 (R1135 ⑤, the user 2026-12-23: "왼쪽에서는 실제로 마우스로 클릭 하거나
    // 버튼을 눌렀을 때 기물이 스킬을 보여줄 수 있어야 함 인 게임에서", "동영상 말고 3d로", "카메라가 자연스럽게 움직이고 공간좌표도 움직일 수 있게"):
    // the match's own body, skill code, effects and sounds. The page is seen by the show's camera meanwhile: from where the
    // piece stands on the lobby's stand (LobbyStage.Theatre.cs) out to where the skill is seen best, after the piece as it
    // moves, and back to the stand.
    public interface ISkillShow : IDisposable
    {
        // From Play until the skill is over and the piece is back on the stand (or Stop).
        bool Playing { get; }
        // key: "F", "E" or "Q"; in Sword Fight the skill's letter, not the key it is on: "E" the edge skill, "T" the third. A skill still going on makes room for it.
        void Play(PieceKind piece, int team, bool sword, string key);
        // The player looks at it from another side (degrees: round it, over it), nearer or further off (1: as it was).
        void Turn(float round, float over);
        void Zoom(float by);
        // At once: the stand as it was.
        void Stop();
    }

    // RagdollLab, which this assembly cannot see, says at start-up how it is made (CodexSkillShow).
    public static class SkillTheatre
    {
        // Told the part of the screen the pieces keep to (fractions from the bottom left).
        public static Func<Func<Rect>, ISkillShow> Open;
    }
}
