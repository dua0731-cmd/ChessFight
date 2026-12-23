using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Text;
using ChessFight.Gameplay;
using ChessFight.PawnRush;
using ChessFight.RagdollLab;
using UnityEngine;

namespace ChessFight.BotPlay
{
    // R1150 (-botHostBenchTrace): every pawn's way through a bench run, 25 times a second - where it was, how fast, what it
    // was told to do and what it stood on - to compare runs point by point and to draw lines from the clean ones
    // (Tools/BotBench/trace.py reads it). Gzip of: "CFTR1\n", an int32 length and that many bytes of JSON (the round: its
    // sections' ids, places and turns), then blocks until the end, all little-endian:
    //   1  a sample: f32 race clock, f64 the obstacles' clock, u8 rows, then rows of RowBytes
    //        u8 seat, u8 state, u16 flags, f32 x y z  vx vy vz  yaw  mx mz  aim yaw, u8 held, u8 pressed, i16 support, f32 sx sy sz
    //   2  a support's name: i16 id, u16 length, UTF-8 "<section index>|<path under the section, name#sibling>"
    //   3  a seat: u8 number, u8 team, u8 length, UTF-8 name
    // Flags as the play record's (fl): 1 ground, 2 dive, 4 held, 8 holding, 16 sprint, 32 out of breath, 64 climbing,
    // 128 floating, 256 flying, 512 on a rope, 1024 on a moving surface. Held: 1 sprint, 2 grab, 4 left button, 8 E.
    // Pressed since the last sample: 1 jump, 2 left button, 4 F, 8 E ability, 16 Q, 32 R. Support: -1 still ground, -2 none.
    // Its place (sx sy sz) is the hips' in the support's own frame.
    sealed class BenchTrace : IDisposable
    {
        const int Every = 2;               // physics steps a sample (50 Hz: 25 a second)

        sealed class Seat
        {
            public int Number, Team;
            public RagdollPawn Pawn;
            public PawnInput Last;
            public int Pressed;
            public short Support;
            public Vector3 At;
        }

        readonly PawnRushRound round;
        readonly List<Seat> seats = new List<Seat>();
        readonly Dictionary<RagdollPawn, Seat> byPawn = new Dictionary<RagdollPawn, Seat>();
        readonly Dictionary<int, short> supports = new Dictionary<int, short>();
        readonly RaycastHit[] hits = new RaycastHit[24];
        BinaryWriter to;
        int step;

        public BenchTrace(string file, PawnRushRound round, int seed, int teamSize)
        {
            this.round = round;
            to = new BinaryWriter(new GZipStream(File.Create(file), System.IO.Compression.CompressionLevel.Fastest), Encoding.UTF8);
            to.Write(Encoding.ASCII.GetBytes("CFTR1\n"));
            var inv = System.Globalization.CultureInfo.InvariantCulture;
            string N(float v) => v.ToString("0.####", inv);
            string P(Vector3 v) => "[" + N(v.x) + "," + N(v.y) + "," + N(v.z) + "]";
            var o = new StringBuilder("{\"ver\":1,\"seed\":").Append(seed).Append(",\"team_size\":").Append(teamSize)
                .Append(",\"start_clock\":").Append(round.StartClock.ToString("0.###", inv)).Append(",\"sections\":[");
            for (int i = 0; i < round.Sections.Count; i++)
            {
                var s = round.Sections[i];
                if (i > 0) o.Append(',');
                if (s == null) { o.Append("null"); continue; }
                o.Append("{\"id\":\"").Append(s.Id).Append("\",\"seed\":").Append(s.Seed).Append(",\"at\":").Append(P(s.transform.position))
                 .Append(",\"yaw\":").Append(N(s.transform.eulerAngles.y)).Append(",\"entry\":").Append(P(s.EntryLocal.position))
                 .Append(",\"exit\":").Append(P(s.ExitLocal.position)).Append('}');
            }
            var head = Encoding.UTF8.GetBytes(o.Append("]}").ToString());
            to.Write(head.Length);
            to.Write(head);
            RagdollPawn.InputGiven += Given;
        }

        public void Add(string name, int team, RagdollPawn pawn)
        {
            var s = new Seat { Number = seats.Count, Team = team, Pawn = pawn };
            seats.Add(s);
            byPawn[pawn] = s;
            var n = Encoding.UTF8.GetBytes(name);
            to.Write((byte)3);
            to.Write((byte)s.Number);
            to.Write((byte)team);
            to.Write((byte)n.Length);
            to.Write(n);
        }

        void Given(RagdollPawn pawn, PawnInput i)
        {
            if (!byPawn.TryGetValue(pawn, out var s)) return;
            s.Last = i;
            s.Pressed |= (i.jump ? 1 : 0) | (i.shove ? 2 : 0) | (i.skill ? 4 : 0) | (i.ability ? 8 : 0) | (i.ability2 ? 16 : 0) | (i.ability3 ? 32 : 0);
        }

        // Before a physics step.
        public void Step(float clock)
        {
            if (to == null || step++ % Every != 0) return;
            int n = 0;
            foreach (var s in seats) if (s.Pawn != null && s.Pawn.Hips != null) { n++; s.Support = Support(s.Pawn, out s.At); }
            to.Write((byte)1);
            to.Write(clock);
            to.Write(ObstacleClock.Now);
            to.Write((byte)n);
            foreach (var s in seats)
            {
                var p = s.Pawn;
                if (p == null || p.Hips == null) continue;
                Vector3 at = p.Hips.position, v = p.Hips.linearVelocity;
                var i = s.Last;
                int fl = (p.Grounded ? 1 : 0) | (p.Diving ? 2 : 0) | (p.BeingHeld ? 4 : 0) | (p.Grabbing ? 8 : 0) | (p.Sprinting ? 16 : 0)
                       | (p.Exhausted ? 32 : 0) | (p.Climbing ? 64 : 0) | (p.Floating ? 128 : 0) | (p.OuterFlying ? 256 : 0) | (p.OnRope ? 512 : 0)
                       | (p.Riding ? 1024 : 0);
                to.Write((byte)s.Number);
                to.Write((byte)p.State);
                to.Write((ushort)fl);
                to.Write(at.x); to.Write(at.y); to.Write(at.z);
                to.Write(v.x); to.Write(v.y); to.Write(v.z);
                to.Write(Yaw(p.Facing));
                to.Write(i.move.x); to.Write(i.move.z);
                to.Write(i.aim.sqrMagnitude > 1e-6f ? Yaw(i.aim) : float.NaN);
                to.Write((byte)((i.sprint ? 1 : 0) | (i.grab ? 2 : 0) | (i.shoveHeld ? 4 : 0) | (i.interact ? 8 : 0)));
                to.Write((byte)s.Pressed);
                to.Write(s.Support);
                to.Write(s.At.x); to.Write(s.At.y); to.Write(s.At.z);
                s.Pressed = 0;
            }
        }

        static float Yaw(Vector3 d) => Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg;

        // What a pawn stands on, as its own feet look for it (RagdollPawn.SenseGround).
        short Support(RagdollPawn p, out Vector3 at)
        {
            at = Vector3.zero;
            Vector3 hips = p.Hips.position;
            int n = Physics.SphereCastNonAlloc(hips + Vector3.up * .05f, .09f, Vector3.down, hits, p.standHeight + .6f, ~0, QueryTriggerInteraction.Ignore);
            Collider under = null;
            float best = float.MaxValue;
            for (int i = 0; i < n; i++)
            {
                var h = hits[i];
                if (h.distance <= 0f || h.distance >= best || h.collider.GetComponentInParent<RagdollPawn>() != null) continue;
                best = h.distance;
                under = h.collider;
            }
            if (under == null) return -2;
            Transform t = under.attachedRigidbody != null ? under.attachedRigidbody.transform : null;
            if (t == null)
            {
                var moving = under.GetComponentInParent<IMovingSurface>() as Component;
                if (moving == null) return -1;
                t = moving.transform;
            }
            at = t.InverseTransformPoint(hips);
            if (supports.TryGetValue(t.GetInstanceID(), out short id)) return id;
            id = (short)supports.Count;
            supports[t.GetInstanceID()] = id;
            var name = Encoding.UTF8.GetBytes(PathOf(t));
            to.Write((byte)2);
            to.Write(id);
            to.Write((ushort)name.Length);
            to.Write(name);
            return id;
        }

        string PathOf(Transform t)
        {
            string path = "";
            for (; t != null; t = t.parent)
            {
                for (int i = 0; i < round.Sections.Count; i++)
                    if (round.Sections[i] != null && round.Sections[i].transform == t) return i + "|" + path;
                path = t.name + "#" + t.GetSiblingIndex() + (path.Length > 0 ? "/" + path : "");
            }
            return "-1|" + path;
        }

        public void Dispose()
        {
            RagdollPawn.InputGiven -= Given;
            to?.Dispose();
            to = null;
        }
    }
}
