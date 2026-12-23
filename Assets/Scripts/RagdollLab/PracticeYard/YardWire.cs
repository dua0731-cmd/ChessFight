using System;
using System.IO;
using ChessFight.Network;
using UnityEngine;

namespace ChessFight.RagdollLab
{
    /// <summary>A yard player's keys as they travel to the PC that simulates the yard (YardWire.Input).</summary>
    public struct YardInput
    {
        public Vector2 move;             // as pressed: x right, y forward
        public float camYaw, camPitch;   // degrees; pitch > 0 looks down
        public bool grab, sprint, shoveHeld, use;
        public bool chess;               // at the chess board in a game (R897: the eagles do not take it)
        public byte jumps, shoves, skills, abilities, homes;   // press counts (wrapping)
        /// <summary>R1043: the newest skill moment this PC has all of up to (SkillEventInbox.Acked; 0 none yet) - the PC
        /// that simulates the yard sends each player the moments after it (YardNet's skills packet).</summary>
        public ushort eventAck;
        public byte ride; // 2 bits in the existing input flags, 0 on earlier builds
    }

    /// <summary>A word of the yard's two-player chess game (R896, YardChess.Duel.cs says what each kind means).</summary>
    public struct ChessNote
    {
        public const byte Seek = 1, SeekOff = 2, Join = 3, Board = 4, Move = 5, Leave = 6, Hold = 7;
        public byte kind, end;
        public ulong a, b;
        public ushort ply;
        public int move;
        public string fen;
    }

    /// <summary>One eagle as the other PCs need to draw it (YardEagle.Net.cs fills and applies it).</summary>
    public struct EagleNet
    {
        public const byte OverWater = 1, Dive = 2, Open = 4, InReach = 8;
        public byte mode, flags, surges, cries, bumps, settles, dismount;
        public ushort catches, misses;
        public float modeAge, carriedAge;
        public Vector3 pos, velocity, riderOffset;
        public float yaw, speed, climb, vy, boost, lateral, turnRate, beatPhase, beatWeight, fold, reach, hover, effort, skim, drag;
        public float riderLean, riderArms, riderLook, riderDrop;
        public ulong rider, carried;
        /// <summary>On its perch with nobody on it: only the first bytes travel.</summary>
        public bool Short => mode == 0 && rider == 0;
    }

    /// <summary>
    /// The practice yard's own packets (R895): a player's keys to the PC that simulates the yard, the eagles back, a
    /// line for one player's screen, and (R967) an emote asked for and started. The pawns travel as the matches' snapshots do (RagdollNetProtocol.Snapshot), the
    /// practice bots in a second one under the room's number turned by <see cref="BotSalt"/>, and (R1043) the pieces'
    /// skills as a match's do (RagdollNetProtocol.Skills: the busy pieces' states and the skill moments). Every packet starts with
    /// <see cref="Magic"/>, a type and the room's number; one for another room, or cut short, is refused.
    /// </summary>
    public static class YardWire
    {
        public const uint Magic = 0x44524159;   // "YARD"
        public const byte TypeInput = 1, TypeState = 2, TypeTell = 3, TypeChess = 4, TypeEmote = 5;
        public const ulong BotSalt = 0x00000000B0750000UL;
        public const int MaxEagles = 8, MaxBytes = 1024;
        public const int InputBytes = 4 + 1 + 8 + 4 + 4 + 2 + 2 + 2 + 1 + 5 + 2;   // 35 (R1043: + the skill moments' ack)
        const int Header = 4 + 1 + 8;

        static readonly PacketStreams streams = new PacketStreams(MaxBytes);

        public static byte TypeOf(byte[] bytes) =>
            bytes != null && bytes.Length >= Header && BitConverter.ToUInt32(bytes, 0) == Magic ? bytes[4] : (byte)0;

        static BinaryWriter Begin(byte type, ulong match)
        {
            var w = streams.Begin();
            w.Write(Magic);
            w.Write(type);
            w.Write(match);
            return w;
        }

        static BinaryReader Open(byte[] bytes, byte type, ulong match)
        {
            if (TypeOf(bytes) != type || bytes.Length > MaxBytes) return null;
            var r = streams.Open(bytes);
            r.ReadUInt32();
            r.ReadByte();
            return r.ReadUInt64() == match ? r : null;
        }

        static short Q(float v, float scale) => (short)Mathf.Clamp(Mathf.RoundToInt(v * scale), short.MinValue, short.MaxValue);
        static ushort U(float v, float scale) => (ushort)Mathf.Clamp(Mathf.RoundToInt(v * scale), 0, ushort.MaxValue);
        static byte B(float v) => (byte)Mathf.Clamp(Mathf.RoundToInt(v * 255f), 0, 255);
        static ushort Angle(float degrees) => (ushort)(Mathf.RoundToInt(Mathf.Repeat(degrees, 360f) / 360f * 65536f) & 0xFFFF);

        // ---------------------------------------------------------------- a player's keys

        // R1138: timeMs - the yard's time of the picture this player sees (YardPicture.Stamp; 0: it has drawn none yet).
        public static byte[] Input(ulong match, uint sequence, uint timeMs, in YardInput i)
        {
            var w = Begin(TypeInput, match);
            w.Write(sequence);
            w.Write(timeMs);
            w.Write((sbyte)Mathf.RoundToInt(Mathf.Clamp(i.move.x, -1f, 1f) * 127f));
            w.Write((sbyte)Mathf.RoundToInt(Mathf.Clamp(i.move.y, -1f, 1f) * 127f));
            w.Write(Angle(i.camYaw));
            w.Write(Q(i.camPitch, 100f));
            w.Write((byte)((i.grab ? 1 : 0) | (i.sprint ? 2 : 0) | (i.shoveHeld ? 4 : 0) | (i.use ? 8 : 0) | (i.chess ? 16 : 0) | ((i.ride & 3) << 5)));
            w.Write(i.jumps); w.Write(i.shoves); w.Write(i.skills); w.Write(i.abilities); w.Write(i.homes);
            w.Write(i.eventAck);
            return streams.Finish();
        }

        public static bool ReadInput(byte[] bytes, ulong match, out uint sequence, out uint timeMs, out YardInput i)
        {
            sequence = timeMs = 0;
            i = default;
            if (bytes == null || bytes.Length != InputBytes) return false;
            var r = Open(bytes, TypeInput, match);
            if (r == null) return false;
            sequence = r.ReadUInt32();
            timeMs = r.ReadUInt32();
            i.move = new Vector2(r.ReadSByte() / 127f, r.ReadSByte() / 127f);
            i.camYaw = r.ReadUInt16() / 65536f * 360f;
            i.camPitch = Mathf.Clamp(r.ReadInt16() / 100f, -89f, 89f);
            byte flags = r.ReadByte();
            i.grab = (flags & 1) != 0; i.sprint = (flags & 2) != 0; i.shoveHeld = (flags & 4) != 0; i.use = (flags & 8) != 0;
            i.chess = (flags & 16) != 0;
            i.ride = (byte)((flags >> 5) & 3);
            i.jumps = r.ReadByte(); i.shoves = r.ReadByte(); i.skills = r.ReadByte(); i.abilities = r.ReadByte(); i.homes = r.ReadByte();
            i.eventAck = r.ReadUInt16();
            return true;
        }

        // ---------------------------------------------------------------- the eagles

        public static byte[] State(ulong match, uint tick, uint hostMs, EagleNet[] eagles, int count)
        {
            count = Mathf.Clamp(count, 0, Mathf.Min(MaxEagles, eagles != null ? eagles.Length : 0));
            var w = Begin(TypeState, match);
            w.Write(tick);
            w.Write(hostMs);
            w.Write((byte)count);
            for (int n = 0; n < count; n++)
            {
                var s = eagles[n];
                bool whole = !s.Short;
                w.Write((byte)((s.mode & 0x7F) | (whole ? 0x80 : 0)));
                w.Write(s.flags); w.Write(s.surges); w.Write(s.cries); w.Write(s.bumps); w.Write(s.settles);
                w.Write(s.catches); w.Write(s.misses);
                if (!whole) continue;
                w.Write(U(s.modeAge, 100f));
                w.Write(s.pos.x); w.Write(s.pos.y); w.Write(s.pos.z);
                w.Write(Angle(s.yaw));
                w.Write(Q(s.velocity.x, 100f)); w.Write(Q(s.velocity.y, 100f)); w.Write(Q(s.velocity.z, 100f));
                w.Write(Q(s.speed, 100f)); w.Write(Q(s.climb, 100f)); w.Write(Q(s.vy, 100f)); w.Write(Q(s.boost, 100f)); w.Write(Q(s.lateral, 100f));
                w.Write(Q(s.turnRate, 50f));
                w.Write(s.beatPhase);
                w.Write(B(s.beatWeight)); w.Write(B(s.fold)); w.Write(B(s.reach)); w.Write(B(s.hover)); w.Write(B(s.effort)); w.Write(B(s.skim)); w.Write(B(s.drag));
                w.Write(s.rider); w.Write(s.carried);
                w.Write(U(s.carriedAge, 100f));
                w.Write(Q(s.riderOffset.x, 1000f)); w.Write(Q(s.riderOffset.y, 1000f)); w.Write(Q(s.riderOffset.z, 1000f));
                w.Write(Q(s.riderLean, 100f)); w.Write(Q(s.riderArms, 100f)); w.Write(Q(s.riderLook, 100f)); w.Write(Q(s.riderDrop, 1000f));
                w.Write(s.dismount);
            }
            return streams.Finish();
        }

        /// <summary>False for anything that is not a whole eagles packet of this room. <paramref name="into"/> must hold
        /// <see cref="MaxEagles"/>.</summary>
        public static bool ReadState(byte[] bytes, ulong match, out uint tick, out uint hostMs, EagleNet[] into, out int count)
        {
            tick = hostMs = 0;
            count = 0;
            var r = Open(bytes, TypeState, match);
            if (r == null || into == null || bytes.Length < Header + 9) return false;
            try
            {
                tick = r.ReadUInt32();
                hostMs = r.ReadUInt32();
                int n = r.ReadByte();
                if (n > MaxEagles || n > into.Length) return false;
                for (int k = 0; k < n; k++)
                {
                    var s = new EagleNet();
                    byte head = r.ReadByte();
                    s.mode = (byte)(head & 0x7F);
                    s.flags = r.ReadByte(); s.surges = r.ReadByte(); s.cries = r.ReadByte(); s.bumps = r.ReadByte(); s.settles = r.ReadByte();
                    s.catches = r.ReadUInt16(); s.misses = r.ReadUInt16();
                    if ((head & 0x80) != 0)
                    {
                        s.modeAge = r.ReadUInt16() / 100f;
                        s.pos = new Vector3(r.ReadSingle(), r.ReadSingle(), r.ReadSingle());
                        s.yaw = r.ReadUInt16() / 65536f * 360f;
                        s.velocity = new Vector3(r.ReadInt16(), r.ReadInt16(), r.ReadInt16()) / 100f;
                        s.speed = r.ReadInt16() / 100f; s.climb = r.ReadInt16() / 100f; s.vy = r.ReadInt16() / 100f;
                        s.boost = r.ReadInt16() / 100f; s.lateral = r.ReadInt16() / 100f;
                        s.turnRate = r.ReadInt16() / 50f;
                        s.beatPhase = r.ReadSingle();
                        s.beatWeight = r.ReadByte() / 255f; s.fold = r.ReadByte() / 255f; s.reach = r.ReadByte() / 255f; s.hover = r.ReadByte() / 255f;
                        s.effort = r.ReadByte() / 255f; s.skim = r.ReadByte() / 255f; s.drag = r.ReadByte() / 255f;
                        s.rider = r.ReadUInt64(); s.carried = r.ReadUInt64();
                        s.carriedAge = r.ReadUInt16() / 100f;
                        s.riderOffset = new Vector3(r.ReadInt16(), r.ReadInt16(), r.ReadInt16()) / 1000f;
                        s.riderLean = r.ReadInt16() / 100f; s.riderArms = r.ReadInt16() / 100f; s.riderLook = r.ReadInt16() / 100f; s.riderDrop = r.ReadInt16() / 1000f;
                        s.dismount = r.ReadByte();
                        if (float.IsNaN(s.pos.x + s.pos.y + s.pos.z + s.beatPhase) || float.IsInfinity(s.pos.x + s.pos.y + s.pos.z + s.beatPhase)) return false;
                    }
                    into[k] = s;
                }
                count = n;
                return true;
            }
            catch (EndOfStreamException) { return false; }
        }

        // ---------------------------------------------------------------- the two-player chess game (R896, YardChess.Duel.cs)

        public const int MaxFen = 100;

        public static byte[] Chess(ulong match, in ChessNote n)
        {
            var w = Begin(TypeChess, match);
            w.Write(n.kind);
            w.Write(n.a);
            w.Write(n.b);
            w.Write(n.ply);
            w.Write(n.move);
            w.Write(n.end);
            string fen = n.fen ?? "";
            int length = Mathf.Min(fen.Length, MaxFen);
            w.Write((byte)length);
            for (int i = 0; i < length; i++) w.Write((byte)(fen[i] < 128 ? fen[i] : '?'));
            return streams.Finish();
        }

        public static bool ReadChess(byte[] bytes, ulong match, out ChessNote n)
        {
            n = default;
            var r = Open(bytes, TypeChess, match);
            if (r == null) return false;
            try
            {
                n.kind = r.ReadByte();
                n.a = r.ReadUInt64();
                n.b = r.ReadUInt64();
                n.ply = r.ReadUInt16();
                n.move = r.ReadInt32();
                n.end = r.ReadByte();
                int length = r.ReadByte();
                if (length > MaxFen || bytes.Length != Header + 1 + 8 + 8 + 2 + 4 + 1 + 1 + length) return false;
                var text = new char[length];
                for (int i = 0; i < length; i++) text[i] = (char)r.ReadByte();
                n.fen = new string(text);
                return true;
            }
            catch (EndOfStreamException) { return false; }
        }

        // ---------------------------------------------------------------- a line for one player's screen

        public static byte[] Tell(ulong match, byte code)
        {
            var w = Begin(TypeTell, match);
            w.Write(code);
            return streams.Finish();
        }

        public static bool ReadTell(byte[] bytes, ulong match, out byte code)
        {
            code = 0;
            if (bytes == null || bytes.Length != Header + 1) return false;
            var r = Open(bytes, TypeTell, match);
            if (r == null) return false;
            code = r.ReadByte();
            return true;
        }

        // ---------------------------------------------------------------- an emote (R967, YardNet)

        /// <summary>An emote word: a player's ask to the PC that runs the yard (<see cref="EmoteAsk"/>: value = the key's
        /// slot, Ctrl+n), or that PC telling everybody one started (<see cref="EmoteShown"/>: who, value =
        /// EmoteSlots.Pack(piece, emote), where it stands and which way it faces).</summary>
        public const byte EmoteAsk = 1, EmoteShown = 2;
        public const int EmoteBytes = Header + 1 + 8 + 1 + 12 + 2;   // 37

        public static byte[] Emote(ulong match, byte kind, ulong who, byte value, Vector3 ground, Vector3 facing)
        {
            var w = Begin(TypeEmote, match);
            w.Write(kind);
            w.Write(who);
            w.Write(value);
            w.Write(ground.x); w.Write(ground.y); w.Write(ground.z);
            w.Write(Angle(Mathf.Atan2(facing.x, facing.z) * Mathf.Rad2Deg));
            return streams.Finish();
        }

        public static bool ReadEmote(byte[] bytes, ulong match, out byte kind, out ulong who, out byte value, out Vector3 ground, out Vector3 facing)
        {
            kind = value = 0;
            who = 0;
            ground = facing = Vector3.zero;
            if (bytes == null || bytes.Length != EmoteBytes) return false;
            var r = Open(bytes, TypeEmote, match);
            if (r == null) return false;
            kind = r.ReadByte();
            who = r.ReadUInt64();
            value = r.ReadByte();
            ground = new Vector3(r.ReadSingle(), r.ReadSingle(), r.ReadSingle());
            float yaw = r.ReadUInt16() / 65536f * 360f * Mathf.Deg2Rad;
            facing = new Vector3(Mathf.Sin(yaw), 0f, Mathf.Cos(yaw));
            if (float.IsNaN(ground.x + ground.y + ground.z) || float.IsInfinity(ground.x + ground.y + ground.z)) return false;
            return kind == EmoteAsk || kind == EmoteShown;
        }
    }
}
