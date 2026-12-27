using System.Collections;
using ChessFight.Network;
using UnityEngine;

namespace ChessFight.RagdollLab
{
    /// <summary>
    /// R1155 (12-27): one that was floored gets up and walks off with the grab key down just as it does without it. A hand takes hold of whatever is
    /// nearest, and for one that lies there that was the floor: it held on to it for as long as the key was down, about ten times in the team's four
    /// matches of 12-26. RagdollPawn.OwnFloor passes the floor over. Run alone: -ragdollOnly OwnFloor
    /// </summary>
    public partial class LabAutoTest
    {
        const float FloorUp = 2.2f, FloorWalks = 1.6f;   // s by when it is on its feet; s that it walks after that

        IEnumerator OwnFloor()
        {
            Vector3 o = new Vector3(320f, 0f, 200f);
            var floor = new GameObject("own-floor");
            floor.transform.position = o + Vector3.down * 0.5f;
            floor.AddComponent<BoxCollider>().size = new Vector3(40f, 1f, 40f);
            int n = 0, up = 0, walked = 0;
            float held = 0f, way = 99f;
            string bad = "";
            foreach (PieceKind piece in new[] { PieceKind.Pawn, PieceKind.Rook, PieceKind.Knight, PieceKind.Bishop, PieceKind.Queen, PieceKind.King })
            {
                var pawn = SpawnRush(o + Vector3.back * 6f, Vector3.forward, "floored");
                pawn.SetPiece(piece);
                yield return Sim(0.8f);
                pawn.Knockdown("시험", 0f);
                float holds = 0f;
                yield return Sim(FloorUp, () => { Drive(pawn, Vector3.zero, grab: true); if (pawn.HoldingEnvironment()) holds += Dt; });
                bool stands = pawn.State == PawnState.Active && pawn.HipsTilt < 25f;
                Vector3 from = pawn.Hips.position;
                yield return Sim(FloorWalks, () => { Drive(pawn, Vector3.forward, grab: true); if (pawn.HoldingEnvironment()) holds += Dt; });
                float went = Flat(pawn.Hips.position - from).magnitude;
                n++;
                if (stands) up++;
                if (went > 2f) walked++;
                if (!stands || went <= 2f || holds >= 0.1f) bad += $" {ChessPieces.Name(piece)}({(stands ? "섬" : "누워 있음")}, 바닥 {holds:F1}초, {went:F1} m)";
                held = Mathf.Max(held, holds);
                way = Mathf.Min(way, went);
                yield return Clear();
            }
            Report("쓰러졌다가 잡기 키를 누른 채로도 일어나 걸어감 (누운 바닥을 붙잡지 않음)", up == n && walked == n && held < 0.1f,
                $"일어선 기물 {up}/{n}, 걸어간 기물 {walked}/{n} (가장 짧게 {way:F1} m), 바닥을 붙잡은 시간 {held:F1}초까지{(bad.Length > 0 ? "," + bad : "")}");
            Destroy(floor);
        }
    }
}
