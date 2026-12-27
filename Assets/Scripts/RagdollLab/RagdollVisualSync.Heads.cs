using ChessFight.Network;
using UnityEngine;

namespace ChessFight.RagdollLab
{
    // R1155: the heads of two in a hold. The pieces have large heads on short bodies: an arm's length apart those two were in one another, the
    // muzzle of a knight in the neck of a queen. Each turns its head from the other one, back and to the side, as far as that takes.
    // Drawing only, the same on every screen.
    public partial class RagdollVisualSync
    {
        // How far it may be turned: degrees back from the other one, and to a side.
        static readonly float[] Backs = { 0f, 9f, 18f, 27f }, Asides = { 0f, 18f, -18f, 36f, -36f };
        const float RookBack = 0.3f;                   // times as far does a rook's go back: it is a tower, and hardly bends
        const float AwayCost = 0.02f, AwayKeep = 0.1f;   // what a degree costs (against SunkHead); it changes only for one that is better by this
        const float AwayRate = 140f;                   // degrees/s
        const int AwaySpots = 120;                     // so many of a head's places are looked at

        Vector2 away, awayNow;       // degrees back (x) and to a side (y) from the one it holds
        Vector2 asked, askedNow;     // and from one that holds it, who asks for it
        Vector3 askedFrom = Vector3.forward;   // along the floor to that one
        int askedAt = -9;            // the frame of that
        bool askedSoon;              // it is right in front of that one's own: twice as fast

        Quaternion Away(Vector2 by, Vector3 from) =>
            Quaternion.AngleAxis(by.y, Vector3.up) * Quaternion.AngleAxis(-by.x * (pawn.Piece == PieceKind.Rook ? RookBack : 1f), Vector3.Cross(Vector3.up, from));

        /// <summary>One that holds this one asks for its head to be turned so far from it, this frame.</summary>
        void AskAway(Vector2 by, Vector3 from, bool soon)
        {
            if (askedAt == Time.frameCount && by.sqrMagnitude <= asked.sqrMagnitude) return;   // (two hold it: the one that needs more)
            asked = by;
            askedFrom = from;
            askedAt = Time.frameCount;
            askedSoon = soon;
        }

        /// <summary>After it is posed: its head as the one that holds it needs it.</summary>
        void DrawAsked()
        {
            askedNow = Vector2.MoveTowards(askedNow, Time.frameCount - askedAt <= 1 ? asked : Vector2.zero, (askedSoon ? 2f : 1f) * AwayRate * Time.deltaTime);
            if (askedNow == Vector2.zero) return;
            Quaternion by = Away(askedNow, askedFrom);
            if (wasAt == null) { wasAt = new Vector3[entries.Length]; wasTurned = new Quaternion[entries.Length]; }
            for (int i = 0; i < entries.Length; i++)
                if (entries[i].driverA == (int)BodyId.Head && entries[i].bone != null) wasTurned[i] = entries[i].bone.rotation;
            for (int i = 0; i < entries.Length; i++)
                if (entries[i].driverA == (int)BodyId.Head && entries[i].bone != null) entries[i].bone.rotation = by * wasTurned[i];
        }

        Vector3[] headAt;
        int heads;

        /// <summary>
        /// For the stance that was found: how far this one's head and that of the one it holds are turned from each other. Both bodies' places are
        /// known (PlaceAll), and the held one's cuts (Slice).
        /// </summary>
        void FindAway(RagdollVisualSync body, Vector3 floor, Vector3 neck, Vector3 up)
        {
            StanceMove(stance, floor, out Quaternion turn, out Vector3 to);
            to += nudge;
            Quaternion nod = HeadMove(stance, turn, up, 1f);
            Vector3 joint = turn * (neck - floor) + to;
            for (int i = 0; i < spots.count; i++)
            {
                placeAt[i] = turn * (placeAt[i] - floor) + to;
                if (spots.head[i]) placeAt[i] = joint + nod * (placeAt[i] - joint);
            }
            TakeHead(joint, Quaternion.identity);
            away = BestAway(body, joint, toward, away);
            Quaternion by = Away(away, toward);
            for (int i = 0; i < spots.count; i++)
                if (spots.head[i]) placeAt[i] = joint + by * (placeAt[i] - joint);
            Slice();
            body.Neck(out Vector3 other, out _);
            body.TakeHead(other, Quaternion.Inverse(body.Away(body.askedNow, body.askedFrom)));
            askFor = !rises && grips[lead].spot >= 0 && body.spots.head[grips[lead].spot] ? Vector2.zero : body.BestAway(this, other, -toward, askFor);
        }

        Vector2 askFor;   // what this one asks of the one it holds

        /// <summary>The places of this head, turned about its neck.</summary>
        void TakeHead(Vector3 joint, Quaternion by)
        {
            if (headAt == null) headAt = new Vector3[AwaySpots];
            int all = 0;
            for (int i = 0; i < spots.count; i++) if (spots.head[i]) all++;
            int skip = Mathf.Max(1, Mathf.CeilToInt(all / (float)AwaySpots)), k = 0;
            heads = 0;
            for (int i = 0; i < spots.count && heads < AwaySpots; i++)
                if (spots.head[i] && k++ % skip == 0) headAt[heads++] = joint + by * (placeAt[i] - joint);
        }

        /// <summary>How far this head is best turned from the other one: no deeper in that than need be, and no farther than that takes.</summary>
        Vector2 BestAway(RagdollVisualSync other, Vector3 joint, Vector3 from, Vector2 now)
        {
            Vector2 best = Vector2.zero;
            float least = float.MaxValue;
            foreach (float back in Backs)
                foreach (float aside in Asides)
                {
                    var by = new Vector2(back, aside);
                    float cost = AwayCost * (back + Mathf.Abs(aside)) - (by == now ? AwayKeep : 0f);
                    if (cost >= least) continue;
                    Quaternion turn = Away(by, from);
                    float deep = SunkHeadFree;
                    for (int i = 0; i < heads; i++) deep = Mathf.Max(deep, other.DepthAt(joint + turn * (headAt[i] - joint)));
                    cost += SunkHead * (deep - SunkHeadFree);
                    if (cost >= least) continue;
                    least = cost;
                    best = by;
                }
            return best;
        }
    }
}
