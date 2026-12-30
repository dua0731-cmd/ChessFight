using System;
using System.Collections.Generic;
using System.IO;

namespace ChessFight.Network
{
    // The piece skills online (Docs/Network/SKILLS_ONLINE.md, R111). Everything here is the
    // wire side only, with no Unity, so the rules can be run thousands of times through
    // LinkSimulator in Tests/Network: what a press, a skill's state and a skill's moment
    // look like on the wire, how a lost packet is survived, and how big a packet gets.

    /// <summary>
    /// A wrapping count of presses (D-S7, like MotionProtocol's jumps). The client counts every
    /// press and every input packet carries the count, so a lost packet only delays a press by
    /// one packet (1/60 s) instead of dropping it.
    /// </summary>
    public static class PressCount
    {
        public static byte Add(byte count) { return unchecked((byte)(count + 1)); }

        /// <summary>New presses since <paramref name="consumed"/> (0 = none), which then catches up.</summary>
        public static int Take(byte count, ref byte consumed)
        {
            int n = unchecked((byte)(count - consumed));
            consumed = count;
            return n;
        }
    }

    /// <summary>
    /// The mouse wheel as a player's input carries it (R1227, the bishop's rope): a running count like the presses', so a lost
    /// packet loses no turn of it - in quarter notches, up counting up and down counting down, wrapping.
    /// </summary>
    public struct WheelCount
    {
        public const int PerNotch = 4;
        float rest;
        public byte Count;

        public void Add(float notches)
        {
            if (float.IsNaN(notches) || float.IsInfinity(notches)) return;
            rest += Math.Max(-16f, Math.Min(16f, notches)) * PerNotch;
            int whole = (int)rest;   // toward zero: a touchpad's small turns add up
            rest -= whole;
            Count = unchecked((byte)(Count + whole));
        }

        /// <summary>The notches turned since <paramref name="consumed"/> (up more than 0), which then catches up.</summary>
        public static float Take(byte count, ref byte consumed)
        {
            int n = unchecked((sbyte)(count - consumed));
            consumed = count;
            return n / (float)PerNotch;
        }
    }

    /// <summary>
    /// R1134: a player's numbered inputs begun anew. The host takes only a number newer than the last (one overtaken on the way is
    /// stale), and a game that starts again counts from 1: a player whose game had died while Steam still listed it in the
    /// room, back in its seat, stood still until its numbers passed the old ones - as long as it had played.
    /// </summary>
    public static class InputRestart
    {
        /// <summary>Silent this long before it (s), and this many numbers back (2 s of them): no packet of the same game is
        /// both.</summary>
        public const double SilentSeconds = 1;
        public const uint BackBy = 120;

        /// <summary>Whether number <paramref name="fresh"/> begins a new count after <paramref name="last"/>, heard
        /// <paramref name="silent"/> s ago.</summary>
        public static bool Is(uint fresh, uint last, double silent)
        {
            return silent >= SilentSeconds && fresh < last && last - fresh > BackBy;
        }
    }

    /// <summary>One piece's skill as the others need to draw it (its warnings, cooldown, aim). The
    /// slots mean different things per mode (RagdollPawn.SkillNet maps them); on the wire they are
    /// quantised: times to 1/100 s or 1/10 s, points as WirePoint (1 mm across, 1 cm up, R541), directions to a byte per axis.</summary>
    public struct SkillWireState
    {
        public byte Pawn;                  // the piece: its roster place (SkillWire.Ref)
        public byte Stage, Flags, Flags2;
        public float StageTime;            // s, 0..655
        public float Cooldown, CooldownTotal;   // s, 0..25.5
        public float Dx, Dy, Dz;           // a unit direction (the aim, the charge)
        public float Px, Py, Pz;           // a point (an aimed spot, a landing)
        public float Qx, Qy, Qz;           // a second point (where a slash starts, a leap's spot)
        public byte Target, Other;         // pieces it points at (roster places, SkillWire.None)
        public float A, B;                 // timers of the mode, s, 0..25.5
        public byte C, D;                  // small values of the mode, 0..255
        // JY-skill-lab (the skill loadout window): the skill under way (PawnRushSkillIds, 0 none), and the cooldowns
        // of the piece's second and third slots (Cooldown is the first's), s, 0..25.5.
        public byte Skill;
        public float Cooldown2, Cooldown3;
        // JY-skill-lab, the kits' second version: the fourth slot's cooldown (Q, s, 0..25.5), what its skills leave on a
        // piece (Flags3: light, heavy), and the piece's ultimate gauge (0..1, a byte).
        public float Cooldown4;
        public byte Flags3;
        public float Gauge;
    }

    /// <summary>A skill's moment (a hit, a blast, a landing) for the effects on every screen
    /// (D-S1). Numbered, so it is drawn once however many packets carry it.</summary>
    public struct SkillWireEvent
    {
        public ushort Seq;
        public uint TimeMs;                // host clock when it happened
        public byte Mode;                  // SkillWire.ModePawnRush, ModeRetiredQueenHill, ModeSwordFight
        public byte Kind;
        public byte By, Target;            // roster places, SkillWire.None
        public float X, Y, Z;              // where
        public float Dx, Dy, Dz;           // which way (unit)
        public float Ux, Uy, Uz;           // a second point or a face's normal
        public byte Count;
        public float Size;                 // m or s, 0..655
        public ushort Source;              // the thing it belongs to (a wire's id), 0 = none
        /// <summary>Not sent (R1134): the host tells the moment again for this long (ms) where that is over
        /// SkillWire.EventLifeMs - one of something that stands on the course for a while.</summary>
        public uint KeepMs;
    }

    /// <summary>A bishop's crossed tripwire, the whole of it, in every packet while it lasts: a
    /// player who joins late sees it at once (C11), a new host takes it over (D-S6).</summary>
    public struct SkillWireObject
    {
        public ushort Id;
        public byte Owner;                 // roster place of the bishop
        public float X, Y, Z;              // the middle of its X
        public float Yaw;                  // degrees, which way its X lies
        public float Age;                  // s since it was laid
        public byte Flags;                 // 1 armed, 2 spent
        public byte Trips;
        public float Along0, Along1;       // where along each line it is pulled out, 0..1
        public float Out0, Out1;           // how far each line is pulled out, m (signed, across the line)
    }

    /// <summary>A wooden barricade the rook breaks: standing, or how long until it stands again.</summary>
    public struct SkillWireBarricade
    {
        public byte Index;
        public bool Standing;
        public float RegrowLeft;           // s, 0..25.5
    }

    /// <summary>
    /// A bishop's rope that has caught on something (R1250), the whole of it in every packet while it is there: a player who comes
    /// in late sees it at once, a new host takes a tied one over. An end is on a piece (its roster place: each PC puts it on the
    /// piece as it draws it) or in a place; between them the bends, where it goes round a pillar or an edge.
    /// </summary>
    public sealed class SkillWireRope
    {
        public const int MaxBends = 12;
        /// <summary>Flags: nobody holds it any more (tied at both ends); that end is a peg in the floor.</summary>
        public const byte Tied = 1, NearPeg = 2, FarPeg = 4;
        public ushort Id;
        public byte Owner;                 // roster place of the bishop whose rope it is
        public byte Flags;
        public byte Near, Far;             // the piece at that end (still held: the bishop at the near one), SkillWire.None: a place
        public float NearX, NearY, NearZ, NearUx, NearUy, NearUz;   // that place, and the way out of what it is on (unit)
        public float FarX, FarY, FarZ, FarUx, FarUy, FarUz;
        public float Rest;                 // its length, m
        public float Turns;                // wound round the far piece's legs, signed, +-32
        public float Left;                 // tied: s until it comes loose, 0..25.5
        public byte Trips;                 // who has fallen over it since it was tied
        public int Bends;
        public readonly float[] Bend = new float[MaxBends * 3];   // x, y, z of each, from the near end on

        internal void Reset()
        {
            Id = 0;
            Owner = Near = Far = SkillWire.None;
            Flags = Trips = 0;
            NearX = NearY = NearZ = NearUx = NearUy = NearUz = FarX = FarY = FarZ = FarUx = FarUy = FarUz = Rest = Turns = Left = 0f;
            Bends = 0;
        }
    }

    /// <summary>Everything about the skills a host sends a client in one packet.</summary>
    public sealed class SkillWirePacket
    {
        public uint HostTimeMs;
        /// <summary>The oldest moment the host still keeps: a client that has not got the ones before
        /// it never will, and stops waiting for them.</summary>
        public ushort FirstSeq;
        public readonly List<SkillWireState> States = new List<SkillWireState>();
        public readonly List<SkillWireObject> Wires = new List<SkillWireObject>();
        public readonly List<SkillWireBarricade> Barricades = new List<SkillWireBarricade>();
        public readonly List<SkillWireRope> Ropes = new List<SkillWireRope>();
        public readonly List<SkillWireEvent> Events = new List<SkillWireEvent>();
        readonly Stack<SkillWireRope> spareRopes = new Stack<SkillWireRope>();

        /// <summary>An empty rope to fill in, for <see cref="Ropes"/> (used again after <see cref="Clear"/>), or to give back.</summary>
        public SkillWireRope NewRope()
        {
            var rope = spareRopes.Count > 0 ? spareRopes.Pop() : new SkillWireRope();
            rope.Reset();
            return rope;
        }

        public void GiveBack(SkillWireRope rope) { spareRopes.Push(rope); }

        public void Clear()
        {
            HostTimeMs = 0;
            FirstSeq = 0;
            States.Clear();
            Wires.Clear();
            Barricades.Clear();
            for (int i = 0; i < Ropes.Count; i++) spareRopes.Push(Ropes[i]);
            Ropes.Clear();
            Events.Clear();
        }
    }

    /// <summary>
    /// The skills packet's body. The host fills it each snapshot with every piece that is not idle
    /// (D-S5: an idle one is not in it, so a full twelve-piece snapshot stays as it was), every
    /// wire and barricade, and as many unconfirmed moments as fit in MaxBytes.
    /// </summary>
    public static class SkillWire
    {
        /// <summary>Pawn Rush and Sword Fight events share this packet. Value 1 stays reserved for the retired mode;
        /// Sword Fight states use SwordWire while its events come here.</summary>
        public const byte ModePawnRush = 0, ModeRetiredQueenHill = 1, ModeSwordFight = 2;
        public const byte None = 255;
        public const int HeaderBytes = 4 + 2 + 1 + 1 + 1 + 1 + 1 + 2;   // 13: host time, first seq, five counts, the ropes' bytes (R1250)
        // Points (R541): WirePoint, 8 bytes - x and z over +-8388 m, y over +-320 m. They were 16 bits over +-320 m (+-80 m
        // until R125), short of the Pawn Rush section round's z 580 m, as the ragdoll snapshot (PITFALLS 38).
        const int Point = WirePoint.Bytes;
        public const int StateBytes = 1 + 1 + 1 + 1 + 2 + 1 + 1 + 3 + Point + Point + 1 + 1 + 1 + 1 + 1 + 1 + 3 + 3;   // 39 (JY-skill-lab: + the skill, two more cooldowns; + a fourth, Flags3, the gauge)
        public const int WireBytes = 2 + 1 + Point + 1 + 2 + 1 + 1 + 1 + 1 + 1 + 1;   // 20
        public const int BarricadeBytes = 1 + 1 + 1;
        public const int EventBytes = 2 + 2 + 1 + 1 + 1 + 1 + Point + 3 + Point + 1 + 2 + 2;   // 32
        /// <summary>A bishop's rope (R1250): this much, and for each end that is a place <see cref="RopeEndBytes"/>, for each bend a
        /// point (<see cref="RopeSize"/>): 13 bytes from hand to waist, 35 as a trip rope between two pegs.</summary>
        public const int RopeBytes = 2 + 1 + 1 + 1 + 1 + 2 + 2 + 1 + 1 + 1, RopeEndBytes = Point + 3;   // 13, 11
        public const int MaxStates = 16, MaxWires = 16, MaxBarricades = 8, MaxRopes = 32;
        /// <summary>Room kept for this many moments however many ropes there are (<see cref="RopeFits"/>).</summary>
        public const int EventsBesideRopes = 3;
        /// <summary>How long ago a moment may have happened and still be sent (ms).</summary>
        public const uint EventLifeMs = 1500;

        /// <summary>A piece by its roster place: team and slot are unique in a match and known on every
        /// PC, so a piece costs one byte instead of its eight-byte Steam id.</summary>
        public static byte Ref(int team, int slot)
        {
            if (team < 0 || team > 1 || slot < 0 || slot > 7) return None;
            return (byte)(team * 8 + slot);
        }

        public static void Place(byte reference, out int team, out int slot)
        {
            team = reference == None ? -1 : reference / 8;
            slot = reference == None ? -1 : reference % 8;
        }

        public static bool Newer(ushort value, ushort previous) { return unchecked((short)(value - previous)) > 0; }

        /// <summary>
        /// The host takes a client's confirmed moment number (the input's eventAck). 0 is a client that has none yet: until a
        /// real one comes, the host sends it every moment it keeps (SkillEventLog.First - 1). Taken as a number, 0 hid every
        /// moment numbered 32768 to 65535 from it, and its real confirmations were never "newer" than 0 either, so a client
        /// that met a host past 32767 moments got none at all (R297).
        /// </summary>
        public static void TakeAck(ushort fresh, ref ushort acked, ref bool set)
        {
            if (fresh == 0 || (set && !Newer(fresh, acked))) return;
            acked = fresh;
            set = true;
        }

        public static int Size(int states, int wires, int barricades, int events, int ropeBytes = 0)
        {
            return HeaderBytes + states * StateBytes + wires * WireBytes + barricades * BarricadeBytes + ropeBytes + events * EventBytes;
        }

        /// <summary>How many of <paramref name="events"/> moments fit after the rest, within <paramref name="budget"/> bytes.</summary>
        public static int EventsThatFit(int budget, int states, int wires, int barricades, int events, int ropeBytes = 0)
        {
            int left = budget - Size(states, wires, barricades, 0, ropeBytes);
            return Math.Max(0, Math.Min(events, left / EventBytes));
        }

        /// <summary>One rope's bytes (R1250).</summary>
        public static int RopeSize(SkillWireRope o)
        {
            return RopeBytes + (o.Near == None ? RopeEndBytes : 0) + (o.Far == None ? RopeEndBytes : 0) + o.Bends * Point;
        }

        public static int RopesSize(SkillWirePacket p)
        {
            int sum = 0;
            for (int i = 0; i < p.Ropes.Count; i++) sum += RopeSize(p.Ropes[i]);
            return sum;
        }

        /// <summary>Whether <paramref name="rope"/> still goes into the packet beside the rest and a few moments.</summary>
        public static bool RopeFits(int budget, SkillWirePacket p, SkillWireRope rope)
        {
            return p.Ropes.Count < MaxRopes
                   && Size(p.States.Count, p.Wires.Count, p.Barricades.Count, EventsBesideRopes, RopesSize(p) + RopeSize(rope)) <= budget;
        }

        // ---------------------------------------------------------------- write

        public static void Write(BinaryWriter w, SkillWirePacket p)
        {
            int states = Math.Min(p.States.Count, MaxStates), wires = Math.Min(p.Wires.Count, MaxWires);
            int barricades = Math.Min(p.Barricades.Count, MaxBarricades), events = Math.Min(p.Events.Count, 255);
            if (p.Ropes.Count > MaxRopes) p.Ropes.RemoveRange(MaxRopes, p.Ropes.Count - MaxRopes);
            w.Write(p.HostTimeMs);
            w.Write(p.FirstSeq);
            w.Write((byte)states);
            w.Write((byte)wires);
            w.Write((byte)barricades);
            w.Write((byte)events);
            w.Write((byte)p.Ropes.Count);
            w.Write((ushort)RopesSize(p));
            for (int i = 0; i < states; i++)
            {
                var s = p.States[i];
                w.Write(s.Pawn);
                w.Write(s.Stage);
                w.Write(s.Flags);
                w.Write(s.Flags2);
                w.Write(Centi(s.StageTime));
                w.Write(Tenth(s.Cooldown));
                w.Write(Tenth(s.CooldownTotal));
                WriteDir(w, s.Dx, s.Dy, s.Dz);
                WritePoint(w, s.Px, s.Py, s.Pz);
                WritePoint(w, s.Qx, s.Qy, s.Qz);
                w.Write(s.Target);
                w.Write(s.Other);
                w.Write(Tenth(s.A));
                w.Write(Tenth(s.B));
                w.Write(s.C);
                w.Write(s.D);
                w.Write(s.Skill);
                w.Write(Tenth(s.Cooldown2));
                w.Write(Tenth(s.Cooldown3));
                w.Write(Tenth(s.Cooldown4));
                w.Write(s.Flags3);
                w.Write(Unit(s.Gauge));
            }
            for (int i = 0; i < wires; i++)
            {
                var o = p.Wires[i];
                w.Write(o.Id);
                w.Write(o.Owner);
                WritePoint(w, o.X, o.Y, o.Z);
                w.Write((byte)(Mod(o.Yaw, 360f) / 360f * 256f) );
                w.Write(Centi(o.Age));
                w.Write(o.Flags);
                w.Write(o.Trips);
                w.Write(Unit(o.Along0));
                w.Write(Unit(o.Along1));
                w.Write(Signed(o.Out0 / 1.27f));
                w.Write(Signed(o.Out1 / 1.27f));
            }
            for (int i = 0; i < barricades; i++)
            {
                var b = p.Barricades[i];
                w.Write(b.Index);
                w.Write((byte)(b.Standing ? 1 : 0));
                w.Write(Tenth(b.RegrowLeft));
            }
            for (int i = 0; i < p.Ropes.Count; i++)
            {
                var o = p.Ropes[i];
                w.Write(o.Id);
                w.Write(o.Owner);
                w.Write(o.Flags);
                w.Write(o.Near);
                w.Write(o.Far);
                w.Write(Centi(o.Rest));
                w.Write(Milli(o.Turns));
                w.Write(Tenth(o.Left));
                w.Write(o.Trips);
                w.Write((byte)o.Bends);
                if (o.Near == None)
                {
                    WritePoint(w, o.NearX, o.NearY, o.NearZ);
                    WriteDir(w, o.NearUx, o.NearUy, o.NearUz);
                }
                if (o.Far == None)
                {
                    WritePoint(w, o.FarX, o.FarY, o.FarZ);
                    WriteDir(w, o.FarUx, o.FarUy, o.FarUz);
                }
                for (int k = 0; k < o.Bends; k++) WritePoint(w, o.Bend[k * 3], o.Bend[k * 3 + 1], o.Bend[k * 3 + 2]);
            }
            for (int i = 0; i < events; i++)
            {
                var e = p.Events[i];
                w.Write(e.Seq);
                uint back = p.HostTimeMs >= e.TimeMs ? p.HostTimeMs - e.TimeMs : 0;
                w.Write((ushort)Math.Min(back, ushort.MaxValue));
                w.Write(e.Mode);
                w.Write(e.Kind);
                w.Write(e.By);
                w.Write(e.Target);
                WritePoint(w, e.X, e.Y, e.Z);
                WriteDir(w, e.Dx, e.Dy, e.Dz);
                WritePoint(w, e.Ux, e.Uy, e.Uz);
                w.Write(e.Count);
                w.Write(Centi(e.Size));
                w.Write(e.Source);
            }
        }

        // ---------------------------------------------------------------- read

        /// <summary>False (and <paramref name="p"/> half filled) for anything malformed: a bad count, a
        /// length that does not add up, a value out of range.</summary>
        public static bool Read(BinaryReader r, int bodyLength, SkillWirePacket p)
        {
            p.Clear();
            if (bodyLength < HeaderBytes) return false;
            p.HostTimeMs = r.ReadUInt32();
            p.FirstSeq = r.ReadUInt16();
            int states = r.ReadByte(), wires = r.ReadByte(), barricades = r.ReadByte(), events = r.ReadByte();
            int ropes = r.ReadByte(), ropeBytes = r.ReadUInt16();
            if (states > MaxStates || wires > MaxWires || barricades > MaxBarricades || ropes > MaxRopes) return false;
            if (bodyLength != Size(states, wires, barricades, events, ropeBytes)) return false;
            for (int i = 0; i < states; i++)
            {
                var s = new SkillWireState();
                s.Pawn = r.ReadByte();
                s.Stage = r.ReadByte();
                s.Flags = r.ReadByte();
                s.Flags2 = r.ReadByte();
                s.StageTime = r.ReadUInt16() / 100f;
                s.Cooldown = r.ReadByte() / 10f;
                s.CooldownTotal = r.ReadByte() / 10f;
                ReadDir(r, out s.Dx, out s.Dy, out s.Dz);
                ReadPoint(r, out s.Px, out s.Py, out s.Pz);
                ReadPoint(r, out s.Qx, out s.Qy, out s.Qz);
                s.Target = r.ReadByte();
                s.Other = r.ReadByte();
                s.A = r.ReadByte() / 10f;
                s.B = r.ReadByte() / 10f;
                s.C = r.ReadByte();
                s.D = r.ReadByte();
                s.Skill = r.ReadByte();
                s.Cooldown2 = r.ReadByte() / 10f;
                s.Cooldown3 = r.ReadByte() / 10f;
                s.Cooldown4 = r.ReadByte() / 10f;
                s.Flags3 = r.ReadByte();
                s.Gauge = r.ReadByte() / 255f;
                if (s.Pawn == None || s.Stage > 4) return false;
                p.States.Add(s);
            }
            for (int i = 0; i < wires; i++)
            {
                var o = new SkillWireObject();
                o.Id = r.ReadUInt16();
                o.Owner = r.ReadByte();
                ReadPoint(r, out o.X, out o.Y, out o.Z);
                o.Yaw = r.ReadByte() / 256f * 360f;
                o.Age = r.ReadUInt16() / 100f;
                o.Flags = r.ReadByte();
                o.Trips = r.ReadByte();
                o.Along0 = r.ReadByte() / 255f;
                o.Along1 = r.ReadByte() / 255f;
                o.Out0 = r.ReadSByte() / 127f * 1.27f;
                o.Out1 = r.ReadSByte() / 127f * 1.27f;
                if (o.Id == 0) return false;
                p.Wires.Add(o);
            }
            for (int i = 0; i < barricades; i++)
            {
                var b = new SkillWireBarricade();
                b.Index = r.ReadByte();
                byte flags = r.ReadByte();
                if (flags > 1) return false;
                b.Standing = flags == 1;
                b.RegrowLeft = r.ReadByte() / 10f;
                p.Barricades.Add(b);
            }
            for (int i = 0; i < ropes; i++)
            {
                if (ropeBytes < RopeBytes) return false;
                var o = p.NewRope();
                p.Ropes.Add(o);
                o.Id = r.ReadUInt16();
                o.Owner = r.ReadByte();
                o.Flags = r.ReadByte();
                o.Near = r.ReadByte();
                o.Far = r.ReadByte();
                o.Rest = r.ReadUInt16() / 100f;
                o.Turns = r.ReadInt16() / 1000f;
                o.Left = r.ReadByte() / 10f;
                o.Trips = r.ReadByte();
                int bends = r.ReadByte();
                if (o.Id == 0 || bends > SkillWireRope.MaxBends) return false;
                o.Bends = bends;
                ropeBytes -= RopeSize(o);
                if (ropeBytes < 0) return false;
                if (o.Near == None)
                {
                    ReadPoint(r, out o.NearX, out o.NearY, out o.NearZ);
                    ReadDir(r, out o.NearUx, out o.NearUy, out o.NearUz);
                }
                if (o.Far == None)
                {
                    ReadPoint(r, out o.FarX, out o.FarY, out o.FarZ);
                    ReadDir(r, out o.FarUx, out o.FarUy, out o.FarUz);
                }
                for (int k = 0; k < bends; k++) ReadPoint(r, out o.Bend[k * 3], out o.Bend[k * 3 + 1], out o.Bend[k * 3 + 2]);
            }
            if (ropeBytes != 0) return false;
            for (int i = 0; i < events; i++)
            {
                var e = new SkillWireEvent();
                e.Seq = r.ReadUInt16();
                uint back = r.ReadUInt16();
                e.TimeMs = p.HostTimeMs - back;
                e.Mode = r.ReadByte();
                e.Kind = r.ReadByte();
                e.By = r.ReadByte();
                e.Target = r.ReadByte();
                ReadPoint(r, out e.X, out e.Y, out e.Z);
                ReadDir(r, out e.Dx, out e.Dy, out e.Dz);
                ReadPoint(r, out e.Ux, out e.Uy, out e.Uz);
                e.Count = r.ReadByte();
                e.Size = r.ReadUInt16() / 100f;
                e.Source = r.ReadUInt16();
                if (e.Mode > ModeSwordFight) return false;
                p.Events.Add(e);
            }
            return true;
        }

        // ---------------------------------------------------------------- quantisation

        static ushort Centi(float seconds)
        {
            if (float.IsNaN(seconds)) return 0;
            return (ushort)Math.Max(0, Math.Min(ushort.MaxValue, (int)Math.Round(seconds * 100f)));
        }

        static byte Tenth(float seconds)
        {
            if (float.IsNaN(seconds)) return 0;
            return (byte)Math.Max(0, Math.Min(255, (int)Math.Round(seconds * 10f)));
        }

        static short Milli(float value)
        {
            if (float.IsNaN(value)) return 0;
            return (short)Math.Max(-32000, Math.Min(32000, (int)Math.Round(Math.Max(-1000f, Math.Min(1000f, value)) * 1000f)));
        }

        static byte Unit(float value)
        {
            if (float.IsNaN(value)) return 0;
            return (byte)Math.Max(0, Math.Min(255, (int)Math.Round(value * 255f)));
        }

        static sbyte Signed(float value)
        {
            if (float.IsNaN(value)) return 0;
            return (sbyte)Math.Max(-127, Math.Min(127, (int)Math.Round(value * 127f)));
        }

        static float Mod(float value, float range)
        {
            if (float.IsNaN(value) || float.IsInfinity(value)) return 0f;
            float m = value % range;
            return m < 0f ? m + range : m;
        }

        static void WritePoint(BinaryWriter w, float x, float y, float z) => WirePoint.Write(w, x, y, z);

        static void ReadPoint(BinaryReader r, out float x, out float y, out float z) => WirePoint.Read(r, out x, out y, out z);

        static void WriteDir(BinaryWriter w, float x, float y, float z)
        {
            float length = (float)Math.Sqrt(x * x + y * y + z * z);
            if (length > 1e-6f && !float.IsNaN(length)) { x /= length; y /= length; z /= length; }
            else x = y = z = 0f;
            w.Write(Signed(x));
            w.Write(Signed(y));
            w.Write(Signed(z));
        }

        static void ReadDir(BinaryReader r, out float x, out float y, out float z)
        {
            x = r.ReadSByte() / 127f;
            y = r.ReadSByte() / 127f;
            z = r.ReadSByte() / 127f;
            float length = (float)Math.Sqrt(x * x + y * y + z * z);
            if (length < 0.5f) { x = y = z = 0f; return; }
            x /= length; y /= length; z /= length;
        }
    }

    /// <summary>
    /// The host's list of recent skill moments. Every moment gets the next number and stays until it
    /// is EventLifeMs old; each client is sent the ones after the number it last confirmed (its input
    /// packets carry that), so a moment keeps coming until it has arrived. Over 10% loss that is "once,
    /// late by a packet" instead of the three-times rule of thumb, which still lost one in a thousand.
    /// R1134: the moment of something that stands on the course a while is kept longer
    /// (<see cref="SkillWireEvent.KeepMs"/>), so the numbers kept may have holes, and each client is told the oldest one
    /// still coming to it (<see cref="FirstAfter"/>): it gives up on those between.
    /// </summary>
    public sealed class SkillEventLog
    {
        readonly List<SkillWireEvent> log = new List<SkillWireEvent>();
        ushort next = 1;

        public int Count { get { return log.Count; } }

        /// <summary>The oldest number still kept (the next one when there is none).</summary>
        public ushort First { get { return log.Count > 0 ? log[0].Seq : next; } }

        /// <summary>The number the next moment gets.</summary>
        public ushort Next { get { return next; } }

        /// <summary>The oldest number kept after <paramref name="acked"/> (<see cref="Next"/> when there is none).</summary>
        public ushort FirstAfter(ushort acked)
        {
            for (int i = 0; i < log.Count; i++)
                if (SkillWire.Newer(log[i].Seq, acked)) return log[i].Seq;
            return next;
        }

        public ushort Add(SkillWireEvent e, uint nowMs)
        {
            e.Seq = next;
            next = unchecked((ushort)(next + 1));
            e.TimeMs = nowMs;
            log.Add(e);
            return e.Seq;
        }

        public void Expire(uint nowMs)
        {
            int kept = 0;
            for (int i = 0; i < log.Count; i++)
            {
                if (unchecked((int)(nowMs - log[i].TimeMs)) > (int)Math.Max(SkillWire.EventLifeMs, log[i].KeepMs)) continue;
                if (kept < i) log[kept] = log[i];
                kept++;
            }
            if (kept < log.Count) log.RemoveRange(kept, log.Count - kept);
            // Never more than a few hundred, whatever happens (a burst of hits with nobody confirming).
            if (log.Count > 512) log.RemoveRange(0, log.Count - 512);
        }

        /// <summary>The moments after <paramref name="acked"/>, oldest first, at most <paramref name="max"/>.</summary>
        public void After(ushort acked, int max, List<SkillWireEvent> into)
        {
            into.Clear();
            for (int i = 0; i < log.Count && into.Count < max; i++)
                if (SkillWire.Newer(log[i].Seq, acked)) into.Add(log[i]);
        }

        public void Clear()
        {
            log.Clear();
        }
    }

    /// <summary>
    /// R1134: what a PC does with a moment told after the poses it goes with (its line stood still, or the player came in
    /// later). Up to a second late it is shown as if it were now, later not at all - but that of something which stands on
    /// the course a while (<see cref="SkillWireEvent.KeepMs"/>) is drawn as far on as the thing is by then: a wall begun while
    /// a line stood still for half a second kept 5 m behind the host's solid one until it was built.
    /// </summary>
    public static class SkillEventAge
    {
        /// <summary>A moment later than <see cref="StaleMs"/> is over; one up to <see cref="CatchUpMs"/> late is on time (a slow
        /// frame draws any that late).</summary>
        public const double StaleMs = 1000, CatchUpMs = 50;

        /// <summary>Too late to be shown.</summary>
        public static bool Gone(uint keepMs, double lateMs) { return lateMs > Math.Max(StaleMs, keepMs); }

        /// <summary>To be shown as far on as it is by now.</summary>
        public static bool CatchesUp(uint keepMs, double lateMs) { return keepMs > 0 && lateMs > CatchUpMs && !Gone(keepMs, lateMs); }
    }

    /// <summary>
    /// A client's side of the moments: which ones it has, so each is drawn exactly once whatever the
    /// order and the repeats (C5), and the number it confirms back (everything up to it has arrived).
    /// </summary>
    public sealed class SkillEventInbox
    {
        bool started;
        ushort acked;
        readonly HashSet<ushort> ahead = new HashSet<ushort>();

        public bool Started { get { return started; } }
        /// <summary>Every moment up to this number has arrived (or will never come).</summary>
        public ushort Acked { get { return acked; } }
        /// <summary>Moments that came again after they had arrived (the host resends until confirmed; dropped here).</summary>
        public int Repeats { get; private set; }
        /// <summary>Moments the host gave up on before they ever arrived (lost every time for EventLifeMs: never drawn).</summary>
        public int Missed { get; private set; }

        /// <summary>The packet's oldest kept number: the ones before it are given up on.</summary>
        public void Window(ushort first)
        {
            ushort before = unchecked((ushort)(first - 1));
            if (!started)
            {
                started = true;
                acked = before;
                return;
            }
            if (!SkillWire.Newer(before, acked)) return;
            // The numbers between what had all arrived and the new window's start that never came are lost for good.
            int gap = unchecked((ushort)(before - acked));
            int had = 0;
            foreach (ushort s in ahead)
                if (!SkillWire.Newer(s, before)) had++;
            Missed += System.Math.Max(0, gap - had);
            acked = before;
            ahead.RemoveWhere(s => !SkillWire.Newer(s, acked));
            Advance();
        }

        /// <summary>True the first time a moment's number is seen.</summary>
        public bool Accept(ushort seq)
        {
            if (!started) return false;
            if (!SkillWire.Newer(seq, acked) || ahead.Contains(seq))
            {
                Repeats++;
                return false;
            }
            ahead.Add(seq);
            Advance();
            return true;
        }

        /// <summary>R1134: <see cref="Accept"/>, for a packet's moments in the order they stand in it. The host lists all it
        /// still keeps from the window's start, so a number missing between two of them is one it has let go
        /// (<see cref="SkillWireEvent.KeepMs"/>: the standing ones are kept longer) and will never come. Waited for, each such
        /// hole held the confirming, and with it the moments past the packet's room, until the host moved the window on: a
        /// player who came in while a wall of many legs stood saw one leg after another, over a second late.</summary>
        public bool AcceptNext(ushort seq)
        {
            Window(seq);
            return Accept(seq);
        }

        void Advance()
        {
            while (ahead.Remove(unchecked((ushort)(acked + 1)))) acked = unchecked((ushort)(acked + 1));
        }

        public void Clear()
        {
            started = false;
            acked = 0;
            ahead.Clear();
            Repeats = Missed = 0;
        }
    }

    /// <summary>
    /// How far behind the newest snapshot a client draws (the jitter buffer). R111: measured instead
    /// of a fixed 110 ms. 70 ms rides out one lost snapshot (the next is 67 ms later) or a snapshot
    /// 37 ms late; over that it grows with the measured transit jitter (RFC 3550: how much the
    /// arrival gaps differ from the host's own send gaps), up to 160 ms. The two-PC test (10-10)
    /// saw no stutter at 80..110 ms ping, so it sits near the floor: about 40 ms less between a
    /// press and seeing it. R306 [5]: the floor is two snapshot intervals and a little
    /// (<see cref="FloorSlackMs"/>), never over 70: 70 at 30 snapshots a second as before, 37 at
    /// 60. The interval is read from the snapshots' host times, so the host's rate needs nothing
    /// on the wire.
    /// </summary>
    public sealed class PlaybackDelay
    {
        public const double MinMs = 70, MaxMs = 160, FreeJitterMs = 4;
        /// <summary>R306: the floor's margin over two intervals (a frame's timing, the host's and this PC's).</summary>
        public const double FloorSlackMs = 4;
        /// <summary>R306: the snapshot interval assumed until the gaps say otherwise, and the gaps that count (a host that
        /// stopped a moment says nothing about its rate).</summary>
        public const double DefaultIntervalMs = 1000.0 / 30, LongestGapMs = 200;
        /// <summary>Over this share of snapshots lost, two in a row get likely enough to wait one more snapshot for; it
        /// stops waiting under <see cref="LossyOffShare"/>. One line for both, and a share averaged over a second, put
        /// a 10% link right on it: the extra snapshot went on and off more than once a second (R111 loopback).</summary>
        public const double LossyShare = 0.08, LossyOffShare = 0.05;
        /// <summary>The loss share is averaged over about 128 snapshots at 30 a second (4 s): a lossy link stays lossy for a
        /// while. R1054: over the same 4 s at 60 a second (<see cref="Share"/>).</summary>
        public const double LossAverage = 128;
        /// <summary>How fast the measured jitter wears off: 1/32 of the way a snapshot at 30 a second (about 1 s).</summary>
        public const double JitterFade = 1.0 / 32;
        /// <summary>R1054: <see cref="LongerRun"/> gaps in a row of at least <see cref="LongerGap"/> times the interval - the
        /// host went from 60 to 30 (FastSnapshotGuard, or a player joined) - set the interval to theirs at once instead of a
        /// sixteenth a snapshot, so the floor is two of the new intervals before the buffer runs dry. A hitch is one gap; a
        /// lost snapshot shares its gap.</summary>
        public const double LongerGap = 1.5;
        public const int LongerRun = 3;
        double lastLocal = -1, jitter, loss, interval = DefaultIntervalMs, longerMs;
        int longerRun;
        bool lossy;
        uint lastHost;
        /// <summary>R1134: at 60 a second the floor (37 ms) rides out a silence of 37 ms, at 30 (70 ms) one of 70: a host that
        /// keeps stopping, or a line that holds the snapshots back a moment and lets them go together (a Wi-Fi), showed more.
        /// With this on (Pawn Rush's link, in a match that 60 is new to, once they run; off elsewhere), once it has been silent
        /// longer than two intervals twice within <see cref="StopsKeptMs"/>, the floor covers the second longest of those
        /// silences, up to the <see cref="MinMs"/> of 30 a second - so it shows about what it did at 30, and a screen at 60 frames
        /// waits no longer than then (one at 30 frames reads two snapshots at once, which counts as jitter on top: some 20 ms
        /// longer on such a line, for a picture that no longer stops). One alone changes nothing; switched off, it forgets
        /// them.</summary>
        public bool RidesStops
        {
            get { return ridesStops; }
            set
            {
                if (ridesStops && !value) { stops = 0; stopsFloor = 0; }
                ridesStops = value;
            }
        }
        bool ridesStops;
        public const double StopsKeptMs = 60000;
        /// <summary>R1134: this many lost in a row are a silence, not single losses (<see cref="Arrived"/>).</summary>
        public const int BurstLost = 3;
        readonly double[] stopMs = new double[16];
        readonly uint[] stopAt = new uint[16];
        int stops;
        double stopsFloor;
        double lastReceived = -1;
        /// <summary>R1134: what those silences ask of the floor now (ms), 0 for none.</summary>
        public double StopsFloorMs { get { return stopsFloor; } }
        public double Milliseconds { get; private set; }
        public double JitterMs { get { return jitter; } }
        public double LossShare { get { return loss; } }
        /// <summary>Waiting one snapshot more for the losses.</summary>
        public bool Lossy { get { return lossy; } }
        /// <summary>R306: the host's snapshot interval as its stamps space them (ms, smoothed).</summary>
        public double IntervalMs { get { return interval; } }
        /// <summary>R306: the floor at this interval: two of them and <see cref="FloorSlackMs"/>, at most <see cref="MinMs"/>.</summary>
        public double FloorMs { get { return Math.Min(MinMs, 2 * interval + FloorSlackMs); } }
        /// <summary>R306 [6] (HOST_AUTHORITY P3): how much sooner this PC's own pawn may be drawn - the one snapshot the floor
        /// waits for in case it is lost, but never closer than an interval and the slack to the newest snapshot. A lost
        /// snapshot then holds that pawn still for a moment instead of the drawing waiting for it.</summary>
        public double LeadMs { get { return Math.Max(0, Math.Min(interval, Milliseconds - interval - FloorSlackMs)); } }

        /// <summary>R123: drawn more than this behind its target, the playback clock jumps to it instead of catching up at
        /// 1.15x. A host that stopped for a second (its window dragged, a hitch) left its clients that far behind for about
        /// seven times as long: a 1 s stop drew 2.2 s late and still 1.3 s late 6 s on (loopback, 10-11). Well over the
        /// delay's own range (70..160 ms), so a wobbly link never jumps.</summary>
        public const double JumpBehindMs = 250;

        public PlaybackDelay() { Milliseconds = MinMs; }

        /// <summary>The playback clock one frame of <paramref name="frameMs"/> on: towards <paramref name="targetMs"/> (the
        /// newest snapshot less the delay) a little faster or slower, at once when it fell more than
        /// <see cref="JumpBehindMs"/> behind (<paramref name="jumped"/>), never past <paramref name="newestMs"/>.</summary>
        public static double Advance(double playbackMs, double targetMs, double newestMs, double frameMs, out double rate, out bool jumped)
        {
            jumped = targetMs - playbackMs > JumpBehindMs;
            if (jumped) playbackMs = targetMs;
            double behind = targetMs - playbackMs;
            rate = behind > 60d ? 1.15d : behind > 12d ? 1.04d : behind < -60d ? 0.9d : behind < -12d ? 0.96d : 1d;
            playbackMs += frameMs * rate;
            return playbackMs > newestMs ? newestMs : playbackMs;
        }

        /// <summary>A snapshot stamped <paramref name="hostMs"/> by the host arrived at <paramref name="localMs"/>, after
        /// <paramref name="lostBefore"/> lost ones (a gap in the snapshot numbers). R1134: <paramref name="receivedMs"/> is when
        /// it reached this PC, for <see cref="RidesStops"/> - Steam's time for it, not the frame that read it, so this PC's own
        /// long frame is no silence (below 0: not known).</summary>
        public void Arrived(double localMs, uint hostMs, int lostBefore = 0, double receivedMs = -1)
        {
            // R1054: the slow averages go by time, not by snapshots: at 60 a second a bad patch used to wear off, and the loss
            // share forget, twice as fast as at 30 (Sword Fight's 4 v 4 went to 60).
            double fade = Share(JitterFade, interval), lossWeight = Share(1.0 / LossAverage, interval);
            if (lastLocal >= 0)
            {
                int hostGap = unchecked((int)(hostMs - lastHost));
                double d = Math.Abs((localMs - lastLocal) - hostGap);
                // Up fast (a bad patch shows at once), down slowly (so it does not flicker back).
                jitter += (d - jitter) * (d > jitter ? 0.25 : fade);
                // R306: the host's interval, a lost snapshot's gap shared with it.
                double gap = hostGap / (double)(Math.Max(0, lostBefore) + 1);
                // R1134: how long it was silent, by the host's stamps or on this end. One or two lost are the loss share's to
                // ride out, so their part comes off - but three and more in a row, on a line that loses few otherwise, are a
                // silence like any other (a line that drops 40 ~ 80 ms at a time stood still twice as long as at 30 a second).
                if (RidesStops)
                {
                    double silent = Math.Max(hostGap, lastReceived >= 0 && receivedMs >= 0 ? receivedMs - lastReceived : 0);
                    bool burst = lostBefore >= BurstLost && silent <= LongestGapMs && loss < LossyOffShare;
                    NoteStop(burst ? silent : silent / (Math.Max(0, lostBefore) + 1), hostMs);
                }
                if (gap > 0 && gap <= LongestGapMs)
                {
                    longerRun = gap >= interval * LongerGap ? longerRun + 1 : 0;
                    longerMs = longerRun > 0 ? longerMs + gap : 0;
                    if (longerRun >= LongerRun) { interval = longerMs / longerRun; longerRun = 0; longerMs = 0; }
                    else interval += (gap - interval) / 16;
                }
                else { longerRun = 0; longerMs = 0; }
            }
            for (int i = 0; i < Math.Min(Math.Max(0, lostBefore), 10); i++) loss += (1 - loss) * lossWeight;
            loss -= loss * lossWeight;
            if (loss > LossyShare) lossy = true;
            else if (loss < LossyOffShare) lossy = false;
            lastLocal = localMs;
            lastReceived = receivedMs;
            lastHost = hostMs;
            // Lossy: one snapshot more (at most the 33 ms it was at 30 a second).
            double floor = Math.Max(FloorMs, stopsFloor);
            double ms = floor + 2.5 * Math.Max(0, jitter - FreeJitterMs) + (lossy ? Math.Min(DefaultIntervalMs, interval) : 0);
            Milliseconds = Math.Max(floor, Math.Min(MaxMs, ms));
        }

        /// <summary>R1134: how long it was silent (ms) before the snapshot stamped <paramref name="hostMs"/>: a stop when that
        /// is longer than two intervals and the slack, at more than 30 a second. The last sixteen are kept, each for
        /// <see cref="StopsKeptMs"/>.</summary>
        void NoteStop(double gap, uint hostMs)
        {
            int kept = 0;
            for (int i = 0; i < stops; i++)
            {
                if (unchecked(hostMs - stopAt[i]) > StopsKeptMs) continue;
                stopMs[kept] = stopMs[i];
                stopAt[kept++] = stopAt[i];
            }
            stops = kept;
            if (interval < 0.75 * DefaultIntervalMs && gap > 2 * interval + FloorSlackMs)
            {
                if (stops == stopMs.Length)
                {
                    for (int i = 1; i < stops; i++) { stopMs[i - 1] = stopMs[i]; stopAt[i - 1] = stopAt[i]; }
                    stops--;
                }
                stopMs[stops] = gap;
                stopAt[stops++] = hostMs;
            }
            double longest = 0, second = 0;
            for (int i = 0; i < stops; i++)
            {
                if (stopMs[i] > longest) { second = longest; longest = stopMs[i]; }
                else if (stopMs[i] > second) second = stopMs[i];
            }
            stopsFloor = second > 0 ? Math.Min(MinMs, second + FloorSlackMs) : 0;
        }

        /// <summary>R1054: an average's step for one snapshot <paramref name="intervalMs"/> apart, from its step at 30 a
        /// second (<paramref name="at30"/>): the same share of the way in the same time at any rate (exactly
        /// <paramref name="at30"/> at 30 a second).</summary>
        public static double Share(double at30, double intervalMs)
        {
            double snapshots = Math.Max(0.1, Math.Min(LongestGapMs, intervalMs)) / DefaultIntervalMs;
            return snapshots == 1d ? at30 : 1d - Math.Pow(1d - at30, snapshots);
        }

        public void Reset()
        {
            lastLocal = lastReceived = -1;
            jitter = 0;
            loss = 0;
            lossy = false;
            interval = DefaultIntervalMs;
            longerRun = 0;
            longerMs = 0;
            stops = 0;
            stopsFloor = 0;
            Milliseconds = MinMs;
        }
    }
}
