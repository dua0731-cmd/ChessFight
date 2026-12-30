using System;
using System.Collections.Generic;
using ChessFight.Gameplay;
using ChessFight.Network;
using UnityEngine;

namespace ChessFight.RagdollLab
{
    /// <summary>
    /// The bishops' ropes online (R1235, Docs/Network/SKILLS_ONLINE.md section 8). The host's ropes go whole with every skill packet
    /// (<see cref="SkillWireRope"/>: what each end is on, the bends between, the length, the turns round his legs); the other PCs
    /// keep a copy of each, with its ends on the pieces as they draw them, and judge nothing by it. A new host takes the tied
    /// ones over as they lie. The match's link, the lab's and the practice yard's all go through here.
    /// </summary>
    public sealed partial class SkillRope
    {
        // ---------------------------------------------------------------- the host's

        /// <summary>Every rope here into <paramref name="packet"/>, as many as fit beside the rest of it.</summary>
        public static void Capture(SkillWirePacket packet, int budget, Func<RagdollPawn, byte> refOf)
        {
            foreach (var r in live)
            {
                if (r == null || r.Remote || r.path.Count < 2) continue;
                var o = packet.NewRope();
                if (r.CaptureNet(o, refOf) && SkillWire.RopeFits(budget, packet, o)) packet.Ropes.Add(o);
                else packet.GiveBack(o);
            }
        }

        bool CaptureNet(SkillWireRope o, Func<RagdollPawn, byte> refOf)
        {
            o.Id = NetId;
            o.Owner = Owner != null ? refOf(Owner) : SkillWire.None;
            o.Flags = (byte)((Tied ? SkillWireRope.Tied : 0) | (a.peg ? SkillWireRope.NearPeg : 0) | (b.peg ? SkillWireRope.FarPeg : 0));
            // (On a piece that has no place in the match it cannot be told.)
            if (a.kind != RopeEndKind.Point && (o.Near = refOf(a.piece)) == SkillWire.None) return false;
            if (b.kind != RopeEndKind.Point && (o.Far = refOf(b.piece)) == SkillWire.None) return false;
            if (a.kind == RopeEndKind.Point)
            {
                Vector3 at = At(a), out0 = Out(a);
                o.NearX = at.x; o.NearY = at.y; o.NearZ = at.z;
                o.NearUx = out0.x; o.NearUy = out0.y; o.NearUz = out0.z;
            }
            if (b.kind == RopeEndKind.Point)
            {
                Vector3 at = At(b), out0 = Out(b);
                o.FarX = at.x; o.FarY = at.y; o.FarZ = at.z;
                o.FarUx = out0.x; o.FarUy = out0.y; o.FarUz = out0.z;
            }
            o.Rest = Rest;
            o.Turns = Turns;
            o.Left = Tied ? Left : 0f;
            o.Trips = (byte)Mathf.Clamp(Trips, 0, 255);
            o.Bends = Mathf.Min(bends.Count, SkillWireRope.MaxBends);
            for (int i = 0; i < o.Bends; i++)
            {
                o.Bend[i * 3] = bends[i].at.x;
                o.Bend[i * 3 + 1] = bends[i].at.y;
                o.Bend[i * 3 + 2] = bends[i].at.z;
            }
            return true;
        }

        /// <summary>The way out of what an end that is a place is on, in the world.</summary>
        public static Vector3 Out(in End e) => e.on != null ? e.on.TransformDirection(e.localNormal) : e.normal;

        // ---------------------------------------------------------------- the others' copies

        static readonly HashSet<ushort> told = new HashSet<ushort>();

        /// <summary>The host's ropes as its newest packet has them: this PC's copies follow, and one it no longer has is gone.</summary>
        public static void Apply(SkillWirePacket packet, Func<byte, RagdollPawn> pawnOf)
        {
            told.Clear();
            foreach (var o in packet.Ropes)
            {
                RagdollPawn near = o.Near != SkillWire.None ? pawnOf(o.Near) : null, far = o.Far != SkillWire.None ? pawnOf(o.Far) : null;
                if ((o.Near != SkillWire.None && near == null) || (o.Far != SkillWire.None && far == null)) continue;   // (not here, or not yet)
                told.Add(o.Id);
                Copy(o.Id, o.Owner != SkillWire.None ? pawnOf(o.Owner) : null).Follow(o, near, far);
            }
            for (int i = live.Count - 1; i >= 0; i--)
                if (live[i] == null) live.RemoveAt(i);
                else if (live[i].Remote && !told.Contains(live[i].NetId)) live[i].Drop();
        }

        static SkillRope Copy(ushort id, RagdollPawn owner)
        {
            foreach (var r in live) if (r != null && r.Remote && r.NetId == id && r.Owner == owner) return r;
            var made = new GameObject($"{(owner != null ? owner.DisplayName : "?")} 밧줄 (방장)").AddComponent<SkillRope>();
            made.Remote = true;
            made.NetId = id;
            made.Owner = owner;
            made.Team = owner != null ? owner.Team : Teams.None;
            live.Add(made);
            return made;
        }

        void Follow(SkillWireRope o, RagdollPawn near, RagdollPawn far)
        {
            bool tied = (o.Flags & SkillWireRope.Tied) != 0;
            a = near != null ? new End { kind = tied ? RopeEndKind.Piece : RopeEndKind.Hands, piece = near }
                : new End
                {
                    kind = RopeEndKind.Point, point = new Vector3(o.NearX, o.NearY, o.NearZ), normal = new Vector3(o.NearUx, o.NearUy, o.NearUz),
                    peg = (o.Flags & SkillWireRope.NearPeg) != 0,
                };
            b = far != null ? new End { kind = RopeEndKind.Piece, piece = far }
                : new End
                {
                    kind = RopeEndKind.Point, point = new Vector3(o.FarX, o.FarY, o.FarZ), normal = new Vector3(o.FarUx, o.FarUy, o.FarUz),
                    peg = (o.Flags & SkillWireRope.FarPeg) != 0,
                };
            Tied = tied;
            Rest = o.Rest;
            Turns = o.Turns;
            Left = o.Left;
            Trips = o.Trips;
            bends.Clear();
            for (int i = 0; i < o.Bends; i++)
                bends.Add(new Bend { at = new Vector3(o.Bend[i * 3], o.Bend[i * 3 + 1], o.Bend[i * 3 + 2]), outward = Vector3.up });
            Lay();
        }

        /// <summary>A copy's way from end to end this frame (its pieces move between the host's packets).</summary>
        public void Lay()
        {
            if (!Remote) return;
            path.Clear();
            path.Add(At(a));
            foreach (var c in bends) path.Add(c.at);
            path.Add(At(b));
        }

        /// <summary>The host's word that somebody fell over a rope of <paramref name="owner"/>'s at <paramref name="at"/>: the copy lying nearest
        /// swings (the host's own rope knows for itself).</summary>
        public static void HearTrip(RagdollPawn owner, Vector3 at, Vector3 way)
        {
            SkillRope best = null;
            float near = 1.5f;
            foreach (var r in live)
            {
                if (r == null || !r.Remote || r.Owner != owner) continue;
                for (int i = 1; i < r.path.Count; i++)
                {
                    Vector3 leg = r.path[i] - r.path[i - 1];
                    float u = Mathf.Clamp01(Vector3.Dot(at - r.path[i - 1], leg) / Mathf.Max(1e-4f, leg.sqrMagnitude)), d = Vector3.Distance(at, r.path[i - 1] + leg * u);
                    if (d >= near) continue;
                    near = d;
                    best = r;
                }
            }
            if (best == null) return;
            best.TwangAt = Time.time;
            best.TwangPoint = at;
            best.TwangWay = way;
        }

        // ---------------------------------------------------------------- the host changes, the match is over

        /// <summary>This PC is the host now: the tied ropes it drew are the ropes from here on, with the time and the trips they had left; one
        /// that was still held is gone (its bishop's skill is called off, RagdollPawn.AdoptSkillNet). Its own ones get numbers
        /// past theirs.</summary>
        public static void TakeOver()
        {
            ushort highest = 0;
            for (int i = live.Count - 1; i >= 0; i--)
            {
                var r = live[i];
                if (r == null || !r.Remote) continue;
                if (r.NetId > highest) highest = r.NetId;
                if (!r.Tied) { r.Drop(); continue; }
                r.Remote = false;
                r.placed = false;   // (its bends are found anew from where it lies)
                r.bends.Clear();
                r.StepPath();
            }
            if (highest >= nextNetId) nextNetId = highest == ushort.MaxValue ? (ushort)1 : (ushort)(highest + 1);
        }

        /// <summary>This PC stopped hosting: its ropes are drawn from the new host's packets.</summary>
        public static void HandOver()
        {
            foreach (var r in live) if (r != null) r.Remote = true;
        }

        /// <summary>No rope of a match that is over left lying about.</summary>
        public static void ClearAll()
        {
            for (int i = live.Count - 1; i >= 0; i--) if (live[i] != null) live[i].Drop();
            live.Clear();
        }
    }
}
