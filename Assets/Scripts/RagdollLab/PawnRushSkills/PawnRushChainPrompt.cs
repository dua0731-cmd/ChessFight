using ChessFight.Game;
using ChessFight.Network;
using UnityEngine;

namespace ChessFight.RagdollLab
{
    /// <summary>
    /// R153 (Pawn Rush skill plan v0.3 §5.4): when a teammate rook holds its chain's handle out to the piece played here,
    /// the middle of the screen says so — "우클릭: 잡기" with the rook's name and the seconds left as a ring running out (R1185) —
    /// until it is grabbed, wound back or the chain is gone. Read from the rook's skill state, so it works on every PC.
    /// </summary>
    [DefaultExecutionOrder(240)]
    public class PawnRushChainPrompt : MonoBehaviour
    {
        LabGame game;

        void Awake()
        {
            game = GetComponent<LabGame>();
            if (game == null) game = FindFirstObjectByType<LabGame>();
        }

        void OnGUI()
        {
            var me = game != null ? game.LocalPawn : null;
            if (me == null) return;
            var rook = me.RookOfferingMe();
            if (rook == null || rook.PawnRushSkills == null || Event.current.type != EventType.Repaint) return;
            GUI.depth = -10;
            float left = rook.RookOfferLeft, s = HudGlass.Scale, room = HudRows.TopRoom;
            var said = new HudGlass.Said
            {
                Face = PieceKind.Rook, Team = rook.Team, Ring = Mathf.Clamp01(left / Mathf.Max(.1f, rook.PawnRushSkills.rookAllyWindow)),
                Title = Loc.T("우클릭: 잡기"), Line = Loc.F("{0}(룩)의 사슬 ({1:0.0}초)", rook.DisplayName, left)
            };
            var size = HudGlass.NoticeSize(said, s, room);
            float y = HudRows.Down("chain", HudRows.Chain, Screen.height * .62f, size.y);   // R1174
            HudGlass.Notice(said, new Rect((Screen.width - size.x) * .5f, y, size.x, size.y), s, room);
        }
    }
}
