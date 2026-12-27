using System.Collections;
using ChessFight.Network;
using UnityEngine;

namespace ChessFight.RagdollLab
{
    /// <summary>
    /// R1155 (12-27): one that is carried through the air (RagdollPawn.Fly: the course's eagle, a machine) with the grab key down, as anybody
    /// keeps it who hangs from an eagle. Its hands take hold of nothing it passes and it starts up no wall: the flight alone moves it. Let go of
    /// beside a wall it takes hold of that one as ever. In the team's matches of 12-26 three of the riders who kept the key down started up the
    /// walls they were carried past and were dragged off them again at 20 m/s, one of them at 52 m/s: that counts as flung, and it was put back on
    /// its checkpoint. The carrying here is the eagle's own (CourseEagleFlights.Ride). Run alone: -ragdollOnly GrabCarried
    /// </summary>
    public partial class LabAutoTest
    {
        sealed class CarryPlay
        {
            public Vector3 from, along, keys;     // where the hips start, which way they are carried, what the move keys say
            public float length;                  // m
            public bool climbed, held, lost, flung, down, there, after;   // after: took hold of the wall beside it once it was let go of
            public float fastest, off, climbing;  // m/s; m from where it was to hang; s on a wall
        }

        const float CarrySpeed = 8.5f, CarryGain = 9f, CarryLag = 1f, CarryLagFull = 1.4f, CarryOff = 2.6f, CarryOffFor = 1.2f;   // the eagle's own
        const float CarryAfter = 0.6f;   // s in which one that was let go of beside a wall has hold of it: before it has dropped to the floor

        IEnumerator GrabCarried()
        {
            float speed = Time.timeScale;
            Time.timeScale = 1f;
            Time.captureFramerate = 60;
            var place = new GameObject("grab-carried");
            Vector3 o = new Vector3(260f, 0f, 200f);
            void Box(Vector3 at, Vector3 size)
            {
                var box = new GameObject("grab-carried-wall");
                box.transform.SetParent(place.transform, false);
                box.transform.position = o + at;
                box.AddComponent<BoxCollider>().size = size;
            }
            Box(new Vector3(0f, -0.5f, 0f), new Vector3(60f, 1f, 60f));
            Box(new Vector3(-0.95f, 2.5f, 1.5f), new Vector3(1f, 5f, 12f));       // a wall beside the way, its face 0.45 m from the hips, to where it is let go of
            foreach (float z in new[] { -3.5f, -0.6f, 2.3f, 7f })                 // piers with gaps between them, as near
                Box(new Vector3(9.05f, 2.5f, z), new Vector3(1f, 5f, 1.6f));

            int rides = 0, there = 0, after = 0;
            string bad = "";
            float fastest = 0f, off = 0f, climbing = 0f;
            foreach (PieceKind piece in new[] { PieceKind.Pawn, PieceKind.Rook, PieceKind.Knight, PieceKind.Bishop, PieceKind.Queen, PieceKind.King })
                foreach (var (name, x) in new[] { ("벽", 0f), ("기둥", 10f) })
                {
                    var play = new CarryPlay { from = o + new Vector3(x, 2f, -7f), along = Vector3.forward, keys = new Vector3(-0.9f, 0f, 0.4f), length = 14f };
                    yield return CarryPast(piece, play);
                    rides++;
                    if (play.there && !play.climbed && !play.held && !play.lost && !play.flung && !play.down) there++;
                    else bad += $" {ChessPieces.Name(piece)}/{name}({(play.climbed ? $"벽 탐 {play.climbing:F1}초 " : "")}{(play.held ? "붙잡음 " : "")}{(play.lost ? "놓침 " : "")}{(play.flung ? "튕김 " : "")}{(play.down ? "쓰러짐 " : "")}{play.fastest:F0} m/s, {play.off:F1} m)";
                    if (play.after) after++;
                    fastest = Mathf.Max(fastest, play.fastest);
                    off = Mathf.Max(off, play.off);
                    climbing += play.climbing;
                }
            Report("붙잡기, 독수리에 실려 가는 동안에는 잡기 키를 누르고 있어도 지나가는 벽을 붙잡지 않고, 내려놓으면 다시 붙잡음", there == rides && after == rides,
                $"끝까지 잘 실려 간 것 {there}/{rides}, 내려놓은 자리의 벽을 붙잡은 것 {after}/{rides}, 가장 빠른 순간 {fastest:F1} m/s, 매달릴 자리에서 가장 멀어진 것 {off:F1} m, 벽을 탄 시간 {climbing:F1}초{(bad.Length > 0 ? "," + bad : "")}");
            Destroy(place);
            Time.captureFramerate = 0;
            Time.timeScale = speed;
            yield return Clear();
        }

        IEnumerator CarryPast(PieceKind piece, CarryPlay play)
        {
            var pawn = SpawnRush(play.from + Vector3.down * play.from.y, play.along, "carried");
            pawn.SetPiece(piece);
            yield return Sim(0.6f);
            int downs = pawn.Knockdowns;
            float went = 0f, rate = 1f, away = 0f, since = 0f;
            // Up to where the way begins.
            yield return Sim(0.8f, () =>
            {
                Drive(pawn, play.keys, grab: true);
                pawn.Fly(Vector3.MoveTowards(pawn.Hips.position, play.from, 0.4f), Vector3.zero, 0f, default, CarryGain);
            });
            bool carried = true;
            yield return Sim(play.length / CarrySpeed * 3f, () =>
            {
                Drive(pawn, play.keys, grab: true);
                if (!carried)
                {
                    if ((since += Dt) < CarryAfter) play.after |= pawn.Climbing || pawn.Grabbing;
                    return;
                }
                Vector3 v = pawn.Hips.linearVelocity;
                play.fastest = Mathf.Max(play.fastest, v.magnitude);
                play.flung |= PawnRushRunaway.Flung(v.x, v.y, v.z);
                play.down |= pawn.Knockdowns > downs;
                play.climbed |= pawn.Climbing;
                play.held |= pawn.Grabbing;
                if (pawn.Climbing) play.climbing += Dt;
                went += CarrySpeed * rate * Dt;
                Vector3 want = play.from + play.along * Mathf.Min(went, play.length);
                Vector3 vel = went < play.length ? play.along * (CarrySpeed * rate) : Vector3.zero;
                float d = Vector3.Distance(want, pawn.Hips.position);
                play.off = Mathf.Max(play.off, d);
                away = d > CarryOff ? away + Dt : 0f;
                if (away > CarryOffFor) { play.lost = true; carried = false; pawn.EndFlight(vel * 0.3f); return; }
                float slow = d <= CarryLag ? 1f : Mathf.Clamp(1f - (d - CarryLag) / CarryLagFull, 0.15f, 1f);
                rate = Mathf.MoveTowards(rate, slow, (slow < rate ? 2.5f : 0.8f) * Dt);
                if (went >= play.length && d < 0.6f) { play.there = true; carried = false; pawn.EndFlight(play.along * 1.5f); return; }
                pawn.Fly(want, vel, 0f, default, CarryGain);
            });
            yield return Clear();
        }
    }
}
