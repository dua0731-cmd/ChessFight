using System;
using System.Collections.Generic;
using System.IO;
using ChessFight.Network;
using UnityEngine;

namespace ChessFight.RagdollLab
{
    /// <summary>
    /// One pawn's replicated pose. Only the hips position travels: every joint locks linear motion at
    /// the child's own origin, so the other ten bodies are rebuilt from the parent's rotation.
    /// </summary>
    public sealed class RagdollPose
    {
        public ulong id;
        public Vector3 hips;
        public readonly Quaternion[] rotations = new Quaternion[RagdollPawn.Count];
        public byte state;      // 0 active, 1 ragdoll, 2 getting up
        public bool grounded;
        public bool grabbing;
        public bool snap;       // teleport: render without interpolation
        public bool sprinting;
        public bool exhausted;
        public bool held;       // someone has this pawn by a hand
        public float stamina;   // 0..1, sent as a byte so a client can draw its own gauge
        public float escape;    // 0..1, the struggle meter, so a client draws the escape bar too
        public byte hook;       // HookPhase: put away, held, swinging, flying, reeling in, stuck
        public float hookCharge;    // 0..1, the swing gauge (a byte on the wire)
        public Vector3 hookPoint;   // the flying hook, or where it is stuck
        public byte piece;          // PieceKind (M11): what the pawn has been promoted to
        public uint ack;        // the owner's own send time echoed back, milliseconds (its low 16 bits once read: RagdollWire.AckAge)

        public void CopyFrom(RagdollPose other)
        {
            id = other.id;
            hips = other.hips;
            Array.Copy(other.rotations, rotations, rotations.Length);
            state = other.state;
            grounded = other.grounded;
            grabbing = other.grabbing;
            snap = other.snap;
            sprinting = other.sprinting;
            exhausted = other.exhausted;
            held = other.held;
            stamina = other.stamina;
            escape = other.escape;
            hook = other.hook;
            hookCharge = other.hookCharge;
            hookPoint = other.hookPoint;
            piece = other.piece;
            ack = other.ack;
        }

        public static void Blend(RagdollPose from, RagdollPose to, float t, RagdollPose into)
        {
            into.id = to.id;
            into.hips = Vector3.Lerp(from.hips, to.hips, t);
            for (int i = 0; i < into.rotations.Length; i++)
                into.rotations[i] = Quaternion.Slerp(from.rotations[i], to.rotations[i], t);
            into.state = t < 0.5f ? from.state : to.state;
            into.grounded = t < 0.5f ? from.grounded : to.grounded;
            into.grabbing = t < 0.5f ? from.grabbing : to.grabbing;
            into.snap = to.snap;
            into.sprinting = t < 0.5f ? from.sprinting : to.sprinting;
            into.exhausted = t < 0.5f ? from.exhausted : to.exhausted;
            into.held = t < 0.5f ? from.held : to.held;
            into.stamina = Mathf.Lerp(from.stamina, to.stamina, t);
            into.escape = Mathf.Lerp(from.escape, to.escape, t);
            into.hook = t < 0.5f ? from.hook : to.hook;
            into.hookCharge = Mathf.Lerp(from.hookCharge, to.hookCharge, t);
            // A new throw starts from the hand: blend only while both ends show the same hook.
            into.hookPoint = from.hook == to.hook ? Vector3.Lerp(from.hookPoint, to.hookPoint, t) : to.hookPoint;
            into.piece = to.piece;
            into.ack = to.ack;
        }
    }

    /// <summary>One client's controls as they travel to the host. Move is world XZ, Aim a world unit vector. Used by the
    /// Sword Fight link; the lab link sends <see cref="RagdollLabInput"/> since R111.</summary>
    public struct RagdollNetInput
    {
        public Vector2 move;
        public bool jump, shove, grab, sprint;
        public bool shoveHeld;           // held: the hook's swing
        public bool ability, ability2;   // edges
        public bool interact;            // held
        public Vector3 aim;

        public static RagdollNetInput From(PawnInput input) => new RagdollNetInput
        {
            move = new Vector2(input.move.x, input.move.z), jump = input.jump, shove = input.shove, grab = input.grab,
            sprint = input.sprint, ability = input.ability, ability2 = input.ability2, interact = input.interact,
            aim = input.aim, shoveHeld = input.shoveHeld,
        };

        public PawnInput ToPawnInput() => new PawnInput
        {
            move = new Vector3(move.x, 0f, move.y), jump = jump, shove = shove, grab = grab, sprint = sprint,
            ability = ability, ability2 = ability2, interact = interact, aim = aim, shoveHeld = shoveHeld,
        };
    }

    /// <summary>
    /// The lab link's input (R111). The presses travel as counts (D-S7, like the capsule motor's jumps): every packet
    /// carries the running count of each press, so a lost packet only delays a press by one packet (1/60 s) instead of
    /// losing it - the left click that fires a rook, a pawn's second step, the skill key. The held buttons are plain bits.
    /// It also carries the piece the player asked for and the newest skill moment it has every one up to (the host keeps
    /// sending the rest).
    /// </summary>
    public struct RagdollLabInput
    {
        public Vector2 move;
        public bool grab, sprint;
        public bool shoveHeld;           // held: the hook's swing
        public bool interact;            // held (latched until sent)
        public Vector3 aim;
        public byte jumps, shoves, abilities, abilities2, skills;   // press counts (wrapping)
        /// <summary>2026-11-27: the third slot's key (R, the skill test's), counted like the others.</summary>
        public byte abilities3;
        /// <summary>R1227: the mouse wheel turned while a skill takes it (the bishop's rope), a running count (WheelCount).
        /// Pawn Rush's input only; it waits for the next slot (not in DiffersFrom), as the aim does.</summary>
        public byte wheel;
        public byte pieceAsk, pieceSeq;  // the piece asked for, and a number that changes with every ask (0 = none yet)
        public byte emoteAsk, emoteSeq;  // the emote key's slot asked for (Ctrl+1 .., EmoteSlots; 12-05: or the tease key, PawnRushTease.Ask), and a number that changes with every ask (0 = none yet)
        public ushort eventAck;          // skill moments: everything up to this one has arrived
        // How the link looks from the client (R112, the skill network test screen): the host shows it per player.
        public ushort roundTripMs;       // measured on the snapshots' echo of this player's input times
        public byte delayMs;             // the playback delay (jitter buffer), ms
        public byte lossPercent;         // snapshots lost, %
        // The Sword Fight test link's input only (TypeSwordInput, R121): where this player's camera centre meets the
        // floor, the bishop's and the knight's aimed point (the host has no camera of theirs to take it from).
        public Vector3 aimPoint;
        public bool aimPointSet;
        /// <summary>R236: the edge skill's key (E) is held (the Sword Fight bishop picks his diagonal while it is). It rides in
        /// the lab's grab bit (1); a Sword Fight packet's grab - R1114, the right click held for the charged cut - rides in
        /// bit 32 instead (its right click's press still travels as the cancel press).</summary>
        public bool edgeHeld;
        /// <summary>JY-skill-lab 11-22: the Pawn Rush support key (G) and the skill key (F) held (the lab input's held bits 16
        /// and 32; latched until sent like interact, so a tap shorter than a send still reaches the host).</summary>
        public bool supportHeld, skillHeld;
        /// <summary>R1251: the second and third slot's keys (E, R) held, the lab input's bits 64 and 128 (a prayer lasts as long as
        /// its key is down).</summary>
        public bool abilityHeld, ability3Held;

        /// <summary>The held part of a pawn's input (the presses are counted separately).</summary>
        public void Hold(PawnInput input)
        {
            move = new Vector2(input.move.x, input.move.z);
            grab = input.grab;
            sprint = input.sprint;
            shoveHeld = input.shoveHeld;
            aim = input.aim;
            supportHeld = input.supportHeld;
            skillHeld = input.skillHeld;
            abilityHeld = input.abilityHeld;
            ability3Held = input.ability3Held;
        }

        /// <summary>The held part as a pawn's input; the host adds the presses as edges, one per physics step.</summary>
        public PawnInput Held() => new PawnInput
        {
            move = new Vector3(move.x, 0f, move.y), grab = grab, sprint = sprint, interact = interact, aim = aim, shoveHeld = shoveHeld,
            supportHeld = supportHeld, skillHeld = skillHeld, abilityHeld = abilityHeld, ability3Held = ability3Held,
        };

        /// <summary>R306 [2]: whether this input should go now rather than on its next slot (InputSendGate): a press counted,
        /// a held button changed, a piece or an emote asked for, or the move started, stopped or turned (InputChange). The
        /// aim, the confirmations and the link figures wait for the slot.</summary>
        public bool DiffersFrom(in RagdollLabInput sent) =>
            jumps != sent.jumps || shoves != sent.shoves || abilities != sent.abilities || abilities2 != sent.abilities2 || skills != sent.skills
            || abilities3 != sent.abilities3
            || grab != sent.grab || sprint != sent.sprint || shoveHeld != sent.shoveHeld || interact != sent.interact || edgeHeld != sent.edgeHeld
            || supportHeld != sent.supportHeld || skillHeld != sent.skillHeld || abilityHeld != sent.abilityHeld || ability3Held != sent.ability3Held
            || pieceSeq != sent.pieceSeq || emoteSeq != sent.emoteSeq
            || InputChange.Moved(sent.move.x, sent.move.y, move.x, move.y);
    }

    /// <summary>A decoded snapshot with reusable pose objects (no per-packet allocation).</summary>
    public sealed class RagdollSnapshot
    {
        public uint tick;
        public uint hostTimeMs;
        // The host's obstacle clock (ObstacleClock.Now) when these poses were captured, so a
        // client draws every moving obstacle where the host had it for these poses.
        public double obstacleTime;
        public int count;
        readonly List<RagdollPose> poses = new List<RagdollPose>();

        public RagdollPose At(int index)
        {
            while (poses.Count <= index) poses.Add(new RagdollPose());
            return poses[index];
        }

        public void CopyFrom(RagdollSnapshot other)
        {
            tick = other.tick;
            hostTimeMs = other.hostTimeMs;
            obstacleTime = other.obstacleTime;
            count = other.count;
            for (int i = 0; i < count; i++) At(i).CopyFrom(other.At(i));
        }
    }

    /// <summary>
    /// Wire format for the ragdoll lab. Same shape as MotionProtocol: fixed length, magic, type,
    /// match id, and range checks on every field, so a malformed packet is dropped rather than trusted.
    /// </summary>
    public static class RagdollNetProtocol
    {
        // Bumped with each change to any packet, its history with it (RagdollWire, Core, R297: the snapshot's bytes are there).
        public const uint Magic = RagdollWire.Magic;
        public const byte TypeInput = 1;
        public const byte TypeSnapshot = RagdollWire.TypeSnapshot;
        // The Queen of the Hill round's opened sections (PioneerCourse.Encode), host to clients.
        public const byte TypeMatch = 3;
        // The piece skills (R111): every busy piece's state, the bishops' wires, the barricades and the moments a client
        // has not confirmed yet (SkillWire), host to each client with every snapshot (a big match of Pawn Rush's: SkillsTurn).
        public const byte TypeSkills = 4;
        // A development command to a loopback test client (LoopbackLabLink only; a Steam match drops it).
        public const byte TypeDev = 5;
        // The lab link's input with press counts (R111, RagdollLabInput); TypeInput stays the Sword Fight link's.
        public const byte TypeLabInput = 6;
        // The Sword Fight skill test (R121): the fighters and the floor (SwordWire), host to each client with every
        // snapshot; and a client's input, the lab input with the aimed point after it.
        public const byte TypeSword = 7;
        public const byte TypeSwordInput = 8;
        // R146: the Pawn Rush king's picks from his list, a client's to the host: a number that changes with every call and
        // the two pieces (roster places, SkillWire.None for none), sent a few times over. A host without it ignores the type
        // (CFR9 and the other packets unchanged: an older build still meets this one).
        public const byte TypeKingCall = 9;
        public const int KingCallBytes = 4 + 1 + 8 + 1 + 1 + 1;   // 16
        // R525 (user 11-09: "미니게임 즉시 클리어 치트 필요"): a development build's F6 in a Pawn Rush match, a client's to the
        // host: "my team's next mini-game is done", with a number that changes with every press, sent a few times over. A
        // release build's host ignores it, and so does an older build (it reads lab inputs only).
        public const byte TypeDevClear = 10;
        public const int DevClearBytes = 4 + 1 + 8 + 1;   // 14
        // R529: a development build's flight cheat (F1): fly or stop, for the sender's own pawn.
        public const byte TypeDevFly = 11;
        public const int DevFlyBytes = 4 + 1 + 8 + 1 + 1;   // 15
        // R786 (끼었을 때 되돌아가기, StuckWatch): a Pawn Rush client's "I am stuck and held the key", to the host, with a
        // number that changes with every ask (the host takes a number once and judges for itself). An older host ignores
        // the type (it reads lab inputs only), so an older build still meets this one.
        public const byte TypeUnstuck = 12;
        public const int UnstuckBytes = 4 + 1 + 8 + 1;   // 14
        // JY-skill-lab (the developers' skill tree, PawnRushLoadout). TypeLoadout: the loadout every piece plays by, the
        // host's to everyone - at once when it changes and now and again besides (a PC that has just come in): a number
        // that goes up with every change (never 0), the system, a byte of flags (1 only the room's manager changes it, 2 the
        // support slot off, 4 * the slot count: 1..3, PawnRushLoadout.slotCount), the twenty-four slots, the six stages. TypeLoadoutAsk: one change asked of the host (PawnRushLoadout.Apply's two numbers),
        // numbered like DevClear so the host takes it once.
        // 2026-11-27 (the skill test's options): a second byte of flags (1 the ultimate's slot off, 2 * the cooldowns' step,
        // 8 * the slots' unlock timing - the unlock cheat's three bits until R965 - and 64 the gauge cheat off) and the
        // mini-games each team has cleared (team 0's in bits 0-1, team 1's in bits 2-3: they open the slots the timing keeps
        // closed).
        public const byte TypeLoadout = 13;   // (12 on the skill lab; main's 12 is the unstuck ask)
        public const int LoadoutBytes = 4 + 1 + 8 + 1 + 1 + 1 + 1 + 1 + PawnRushLoadout.Rows * PawnRushLoadout.Slots + PawnRushLoadout.Rows + PawnRushLoadout.PrayOutParts + 2;   // 54 (R1251: + the prayer's options) (six rows since the king has one, four slots since the queen has R)
        public const byte TypeLoadoutAsk = 14;
        // R1251: what the bishop's prayers have left in the match and what each bishop has drawn (PrayerThings.Write's list), the
        // host's to everyone: about fifteen times a second while there is anything, a few times more once all is gone.
        public const byte TypePrayer = 15;
        public const int LoadoutAskBytes = 4 + 1 + 8 + 1 + 1 + 1 + 1;   // 17
        public const int HeaderBytes = 4 + 1 + 8;
        public const int MatchHeaderBytes = 4 + 1 + 8 + 2;
        // JY-sword-rework: 700 (was 400) for the Sword Fight versions' fourth part of the match text (the version, its
        // switches and numbers, each fighter's hurt, gauge and charge); NetworkCoreTests holds twelve fighters with a full
        // feed at 600 bytes or less. The Dev packet's text shares it. Both packets stay under MaxBytes (MaxMatchFits).
        public const int MaxMatchText = 700;
        // A constant division by zero if the match text (or a development command) could outgrow a packet.
        const int MaxMatchFits = 1 / (MatchHeaderBytes + MaxMatchText <= MaxBytes && HeaderBytes + 2 + MaxMatchText <= MaxBytes ? 1 : 0);
        public const int MaxBytes = RagdollWire.MaxBytes;
        public const int MaxPawns = RagdollWire.MaxPawns;
        // Positions travel as WirePoint (Core, R541): x and z a millimetre a step over +-8388 m around the scene origin, y
        // about 1 cm over +-320 m. Every map a ragdoll runs online must fit inside it; it clamps anything further out, and
        // a client then draws the pawn pinned at the edge (PITFALLS 38: 16 bits over +-320 m fell short of the section
        // round's z 580 m).

        // A pawn in the snapshot: 67 bytes, 76 while its hook is out of the hand (RagdollWire, R541; 65 and 72 from R297,
        // 74 before).
        public const int PoseBytes = RagdollWire.PoseBytes;
        public const int SnapshotHeaderBytes = RagdollWire.HeaderBytes;          // 30
        // The wire's bodies are this pawn's: a mismatch does not compile (a constant division by zero).
        const int BodiesMatch = 1 / (RagdollPawn.Count == RagdollWire.Bodies ? 1 : 0);
        public const int InputBytes = 4 + 1 + 8 + 4 + 4 + 1 + 1 + 1 + 3;         // 27
        const int BaseInputBytes = 4 + 1 + 8 + 4 + 4 + 2 + 1 + 3 + 6 + 2 + 2 + 4 + 2;   // 43 (the R key's count since 2026-11-27)
        public const int LabInputBytes = BaseInputBytes + 1;   // 44: the wheel (R1227)
        public const int SwordInputBytes = BaseInputBytes + WirePoint.Bytes;   // 50: the aimed point

        const float SmallestThreeRange = 0.70710678f;

        // R297: one stream, writer and reader for every packet but the snapshot (RagdollWire has its own), all made and
        // read on the main thread. A packet's array lasts until the next one of its length (PacketPool).
        static readonly PacketStreams streams = new PacketStreams(MaxBytes);

        /// <summary>A snapshot of this many pawns whose hooks are all put away or in the hand.</summary>
        public static int SnapshotBytes(int pawns) => SnapshotHeaderBytes + pawns * PoseBytes;

        public static bool Newer(uint value, uint previous) => unchecked((int)(value - previous)) > 0;

        // ---------------------------------------------------------------- input

        public static byte[] Input(ulong session, uint sequence, uint clientTimeMs, in RagdollNetInput input)
        {
            var w = streams.Begin();
            w.Write(Magic);
            w.Write(TypeInput);
            w.Write(session);
            w.Write(sequence);
            w.Write(clientTimeMs);
            w.Write(Signed(input.move.x));
            w.Write(Signed(input.move.y));
            w.Write((byte)((input.jump ? 1 : 0) | (input.shove ? 2 : 0) | (input.grab ? 4 : 0) | (input.sprint ? 8 : 0)
                           | (input.ability ? 16 : 0) | (input.ability2 ? 32 : 0) | (input.interact ? 64 : 0)
                           | (input.shoveHeld ? 128 : 0)));
            // The aim as a direction, a byte per axis: about half a degree, plenty for a thrown hook.
            Vector3 aim = input.aim.sqrMagnitude > 1e-6f ? input.aim.normalized : Vector3.zero;
            w.Write(Signed(aim.x));
            w.Write(Signed(aim.y));
            w.Write(Signed(aim.z));
            return streams.Finish();
        }

        public static bool ReadInput(byte[] bytes, ulong session, out uint sequence, out uint clientTimeMs, out RagdollNetInput input)
        {
            sequence = 0;
            clientTimeMs = 0;
            input = default;
            if (bytes == null || bytes.Length != InputBytes) return false;
            var r = streams.Open(bytes);
            if (r.ReadUInt32() != Magic || r.ReadByte() != TypeInput || r.ReadUInt64() != session) return false;
            sequence = r.ReadUInt32();
            clientTimeMs = r.ReadUInt32();
            input.move = new Vector2(r.ReadSByte() / 127f, r.ReadSByte() / 127f);
            // All eight bits are buttons now (128 = the left button held).
            byte buttons = r.ReadByte();
            input.jump = (buttons & 1) != 0;
            input.shove = (buttons & 2) != 0;
            input.grab = (buttons & 4) != 0;
            input.sprint = (buttons & 8) != 0;
            input.ability = (buttons & 16) != 0;
            input.ability2 = (buttons & 32) != 0;
            input.interact = (buttons & 64) != 0;
            input.shoveHeld = (buttons & 128) != 0;
            if (input.move.sqrMagnitude > 1.05f) input.move = input.move.normalized;
            var aim = new Vector3(r.ReadSByte() / 127f, r.ReadSByte() / 127f, r.ReadSByte() / 127f);
            // Anything but a unit vector or nothing at all is not an aim.
            float length = aim.magnitude;
            input.aim = length < 0.5f ? Vector3.zero : aim / length;
            return true;
        }

        public static byte[] LabInput(ulong session, uint sequence, uint clientTimeMs, in RagdollLabInput input) =>
            WriteInput(TypeLabInput, session, sequence, clientTimeMs, input);

        /// <summary>The Sword Fight test link's input (R121): the lab input, then the aimed point (bit 16 of the held
        /// buttons says it is set).</summary>
        public static byte[] SwordInput(ulong session, uint sequence, uint clientTimeMs, in RagdollLabInput input) =>
            WriteInput(TypeSwordInput, session, sequence, clientTimeMs, input);

        static byte[] WriteInput(byte type, ulong session, uint sequence, uint clientTimeMs, in RagdollLabInput input)
        {
            bool sword = type == TypeSwordInput;
            var w = streams.Begin();
            w.Write(Magic);
            w.Write(type);
            w.Write(session);
            w.Write(sequence);
            w.Write(clientTimeMs);
            w.Write(Signed(input.move.x));
            w.Write(Signed(input.move.y));
            // R1114: a Sword Fight packet's bit 32 is the right click held (its charged cut); the lab's is the skill key held.
            w.Write((byte)(((sword ? input.edgeHeld : input.grab) ? 1 : 0) | (input.sprint ? 2 : 0) | (input.interact ? 4 : 0)
                           | (input.shoveHeld ? 8 : 0) | (sword && input.aimPointSet ? 16 : 0)
                           | (!sword && input.supportHeld ? 16 : 0) | ((sword ? input.grab : input.skillHeld) ? 32 : 0)
                           | (!sword && input.abilityHeld ? 64 : 0) | (!sword && input.ability3Held ? 128 : 0)));
            Vector3 aim = input.aim.sqrMagnitude > 1e-6f ? input.aim.normalized : Vector3.zero;
            w.Write(Signed(aim.x));
            w.Write(Signed(aim.y));
            w.Write(Signed(aim.z));
            w.Write(input.jumps);
            w.Write(input.shoves);
            w.Write(input.abilities);
            w.Write(input.abilities2);
            w.Write(input.skills);
            w.Write(input.abilities3);
            w.Write(input.pieceAsk);
            w.Write(input.pieceSeq);
            w.Write(input.emoteAsk);
            w.Write(input.emoteSeq);
            w.Write(input.eventAck);
            w.Write(input.roundTripMs);
            w.Write(input.delayMs);
            w.Write(input.lossPercent);
            if (sword) WirePoint.Write(w, input.aimPoint.x, input.aimPoint.y, input.aimPoint.z);
            else w.Write(input.wheel);
            return streams.Finish();
        }

        public static bool ReadLabInput(byte[] bytes, ulong session, out uint sequence, out uint clientTimeMs, out RagdollLabInput input) =>
            ReadInput(TypeLabInput, bytes, session, out sequence, out clientTimeMs, out input);

        public static bool ReadSwordInput(byte[] bytes, ulong session, out uint sequence, out uint clientTimeMs, out RagdollLabInput input) =>
            ReadInput(TypeSwordInput, bytes, session, out sequence, out clientTimeMs, out input);

        static bool ReadInput(byte type, byte[] bytes, ulong session, out uint sequence, out uint clientTimeMs, out RagdollLabInput input)
        {
            sequence = 0;
            clientTimeMs = 0;
            input = default;
            bool sword = type == TypeSwordInput;
            if (bytes == null || bytes.Length != (sword ? SwordInputBytes : LabInputBytes)) return false;
            var r = streams.Open(bytes);
            if (r.ReadUInt32() != Magic || r.ReadByte() != type || r.ReadUInt64() != session) return false;
            sequence = r.ReadUInt32();
            clientTimeMs = r.ReadUInt32();
            input.move = new Vector2(r.ReadSByte() / 127f, r.ReadSByte() / 127f);
            byte held = r.ReadByte();
            if (sword && held > 63) return false;
            input.grab = sword ? (held & 32) != 0 : (held & 1) != 0;
            input.edgeHeld = sword && (held & 1) != 0;
            input.sprint = (held & 2) != 0;
            input.interact = (held & 4) != 0;
            input.shoveHeld = (held & 8) != 0;
            input.aimPointSet = sword && (held & 16) != 0;
            input.supportHeld = !sword && (held & 16) != 0;
            input.skillHeld = !sword && (held & 32) != 0;
            input.abilityHeld = !sword && (held & 64) != 0;
            input.ability3Held = !sword && (held & 128) != 0;
            if (input.move.sqrMagnitude > 1.05f) input.move = input.move.normalized;
            var aim = new Vector3(r.ReadSByte() / 127f, r.ReadSByte() / 127f, r.ReadSByte() / 127f);
            float length = aim.magnitude;
            input.aim = length < 0.5f ? Vector3.zero : aim / length;
            input.jumps = r.ReadByte();
            input.shoves = r.ReadByte();
            input.abilities = r.ReadByte();
            input.abilities2 = r.ReadByte();
            input.skills = r.ReadByte();
            input.abilities3 = r.ReadByte();
            input.pieceAsk = r.ReadByte();
            input.pieceSeq = r.ReadByte();
            input.emoteAsk = r.ReadByte();
            input.emoteSeq = r.ReadByte();
            input.eventAck = r.ReadUInt16();
            input.roundTripMs = r.ReadUInt16();
            input.delayMs = r.ReadByte();
            input.lossPercent = r.ReadByte();
            if (sword)
            {
                WirePoint.Read(r, out float ax, out float ay, out float az);
                input.aimPoint = new Vector3(ax, ay, az);
            }
            else input.wheel = r.ReadByte();
            if (input.pieceSeq != 0 && !ChessPieces.IsValid(input.pieceAsk)) return false;
            // (12-05, v71: or the tease key's ask, PawnRushTease.Ask - the tease loop's 메롱, RagdollPawn.PlayEmote)
            if (input.emoteSeq != 0 && !EmoteSlots.IsValid(input.emoteAsk) && input.emoteAsk != ChessFight.Game.PawnRushTease.Ask) return false;
            if (input.lossPercent > 100) return false;
            return true;
        }

        // ---------------------------------------------------------------- the Sword Fight test's state (R121)

        /// <summary>The fighters and the floor (SwordWire, Core): this header, then its body.</summary>
        public static byte[] SwordState(ulong session, SwordWirePacket packet)
        {
            var w = streams.Begin();
            w.Write(Magic);
            w.Write(TypeSword);
            w.Write(session);
            SwordWire.Write(w, packet);
            return streams.Finish();
        }

        public static bool ReadSwordState(byte[] bytes, ulong session, SwordWirePacket into)
        {
            if (into == null || bytes == null || bytes.Length < HeaderBytes + SwordWire.HeaderBytes || bytes.Length > MaxBytes) return false;
            var r = streams.Open(bytes);
            if (r.ReadUInt32() != Magic || r.ReadByte() != TypeSword || r.ReadUInt64() != session) return false;
            try
            {
                return SwordWire.Read(r, bytes.Length - HeaderBytes, into);
            }
            catch (EndOfStreamException)
            {
                return false;
            }
        }

        // ---------------------------------------------------------------- skills (R111)

        /// <summary>The skills packet: this header, then SkillWire's body (Core, tested without Unity).</summary>
        public static byte[] Skills(ulong session, SkillWirePacket packet)
        {
            var w = streams.Begin();
            w.Write(Magic);
            w.Write(TypeSkills);
            w.Write(session);
            SkillWire.Write(w, packet);
            return streams.Finish();
        }

        public static bool ReadSkills(byte[] bytes, ulong session, SkillWirePacket into)
        {
            if (into == null || bytes == null || bytes.Length < HeaderBytes + SkillWire.HeaderBytes || bytes.Length > MaxBytes) return false;
            var r = streams.Open(bytes);
            if (r.ReadUInt32() != Magic || r.ReadByte() != TypeSkills || r.ReadUInt64() != session) return false;
            try
            {
                return SkillWire.Read(r, bytes.Length - HeaderBytes, into);
            }
            catch (EndOfStreamException)
            {
                return false;
            }
        }

        // ---------------------------------------------------------------- development (loopback test link)

        public static byte[] KingCall(ulong session, byte seq, byte a, byte b)
        {
            var w = streams.Begin();
            w.Write(Magic);
            w.Write(TypeKingCall);
            w.Write(session);
            w.Write(seq);
            w.Write(a);
            w.Write(b);
            return streams.Finish();
        }

        public static bool ReadKingCall(byte[] bytes, ulong session, out byte seq, out byte a, out byte b)
        {
            seq = a = b = 0;
            if (bytes == null || bytes.Length != KingCallBytes) return false;
            var r = streams.Open(bytes);
            if (r.ReadUInt32() != Magic || r.ReadByte() != TypeKingCall || r.ReadUInt64() != session) return false;
            seq = r.ReadByte();
            a = r.ReadByte();
            b = r.ReadByte();
            return seq != 0;
        }

        // R525: a development build's "my team's next mini-game is done" (TypeDevClear).
        public static byte[] DevClear(ulong session, byte seq)
        {
            var w = streams.Begin();
            w.Write(Magic);
            w.Write(TypeDevClear);
            w.Write(session);
            w.Write(seq);
            return streams.Finish();
        }

        public static bool ReadDevClear(byte[] bytes, ulong session, out byte seq)
        {
            seq = 0;
            if (bytes == null || bytes.Length != DevClearBytes) return false;
            var r = streams.Open(bytes);
            if (r.ReadUInt32() != Magic || r.ReadByte() != TypeDevClear || r.ReadUInt64() != session) return false;
            seq = r.ReadByte();
            return seq != 0;
        }

        // R529: "fly" or "stop flying" for the sender's own pawn (TypeDevFly), numbered like DevClear (the host takes a
        // number once).
        public static byte[] DevFly(ulong session, byte seq, bool on)
        {
            var w = streams.Begin();
            w.Write(Magic);
            w.Write(TypeDevFly);
            w.Write(session);
            w.Write(seq);
            w.Write((byte)(on ? 1 : 0));
            return streams.Finish();
        }

        // R786: "put me back" (TypeUnstuck), numbered like DevClear.
        public static byte[] Unstuck(ulong session, byte seq)
        {
            var w = streams.Begin();
            w.Write(Magic);
            w.Write(TypeUnstuck);
            w.Write(session);
            w.Write(seq);
            return streams.Finish();
        }

        public static bool ReadUnstuck(byte[] bytes, ulong session, out byte seq)
        {
            seq = 0;
            if (bytes == null || bytes.Length != UnstuckBytes) return false;
            var r = streams.Open(bytes);
            if (r.ReadUInt32() != Magic || r.ReadByte() != TypeUnstuck || r.ReadUInt64() != session) return false;
            seq = r.ReadByte();
            return seq != 0;
        }

        public static bool ReadDevFly(byte[] bytes, ulong session, out byte seq, out bool on)
        {
            seq = 0;
            on = false;
            if (bytes == null || bytes.Length != DevFlyBytes) return false;
            var r = streams.Open(bytes);
            if (r.ReadUInt32() != Magic || r.ReadByte() != TypeDevFly || r.ReadUInt64() != session) return false;
            seq = r.ReadByte();
            on = r.ReadByte() != 0;
            return seq != 0;
        }

        // 팀원 방해 막기 (폰 러쉬 추가판): the way the sender picked for its own pawn (TeamGuardSetting), client to host.
        public const byte TypeTeamGuard = 22;
        public const int TeamGuardBytes = 4 + 1 + 8 + 1;   // 14

        public static byte[] TeamGuard(ulong session, int mode)
        {
            var w = streams.Begin();
            w.Write(Magic);
            w.Write(TypeTeamGuard);
            w.Write(session);
            w.Write((byte)mode);
            return streams.Finish();
        }

        public static bool ReadTeamGuard(byte[] bytes, ulong session, out int mode)
        {
            mode = 0;
            if (bytes == null || bytes.Length != TeamGuardBytes) return false;
            var r = streams.Open(bytes);
            if (r.ReadUInt32() != Magic || r.ReadByte() != TypeTeamGuard || r.ReadUInt64() != session) return false;
            mode = r.ReadByte();
            return mode <= 2;
        }

        // R1260, the rook's stone blocks (RookBlocks): the whole list, the host's to everyone; one ask of a client's own rook (what, the
        // cell, the block's number, its PC's own number for a new one), counted up with every ask.
        public const byte TypeRookBlocks = 23, TypeRookAsk = 24;
        public const int RookAskBytes = 4 + 1 + 8 + 1 + 1 + 2 + 4 + 2 + 2 + 1;   // 26

        public static byte[] RookBlocks(ulong session, byte[] list) => ListOf(TypeRookBlocks, session, list);

        /// <summary>The list of a <see cref="TypeRookBlocks"/> packet (null: not one, or another match's).</summary>
        public static byte[] ReadRookBlocks(byte[] bytes, ulong session) => ReadListOf(TypeRookBlocks, bytes, session);

        public static byte[] RookAsk(ulong session, byte seq, byte what, int x, float y, int z, ushort uid, byte tag)
        {
            var w = streams.Begin();
            w.Write(Magic);
            w.Write(TypeRookAsk);
            w.Write(session);
            w.Write(seq);
            w.Write(what);
            w.Write((short)Mathf.Clamp(x, short.MinValue, short.MaxValue));
            w.Write(y);
            w.Write((short)Mathf.Clamp(z, short.MinValue, short.MaxValue));
            w.Write(uid);
            w.Write(tag);
            return streams.Finish();
        }

        public static bool ReadRookAsk(byte[] bytes, ulong session, out byte seq, out byte what, out int x, out float y, out int z, out ushort uid, out byte tag)
        {
            seq = what = tag = 0;
            x = z = 0;
            y = 0f;
            uid = 0;
            if (bytes == null || bytes.Length != RookAskBytes) return false;
            var r = streams.Open(bytes);
            if (r.ReadUInt32() != Magic || r.ReadByte() != TypeRookAsk || r.ReadUInt64() != session) return false;
            seq = r.ReadByte();
            what = r.ReadByte();
            x = r.ReadInt16();
            y = r.ReadSingle();
            z = r.ReadInt16();
            uid = r.ReadUInt16();
            tag = r.ReadByte();
            return seq != 0 && what >= 1 && what <= 4 && !float.IsNaN(y) && Mathf.Abs(y) < 5000f;
        }

        // JY-skill-lab: the loadout, the host's to everyone (TypeLoadout); with the teams' mini-games cleared (0..3 each).
        public static byte[] Loadout(ulong session, byte rev, PawnRushLoadout loadout, int games0 = 0, int games1 = 0)
        {
            var w = streams.Begin();
            w.Write(Magic);
            w.Write(TypeLoadout);
            w.Write(session);
            w.Write(rev);
            w.Write((byte)loadout.system);
            int count = Mathf.Clamp(loadout.slotCount, 1, PawnRushLoadout.MaxNormal);
            w.Write((byte)((loadout.hostOnly ? 1 : 0) | (loadout.supportOn ? 0 : 2) | (count << 2)));
            w.Write((byte)((loadout.ultOn ? 0 : 1) | (Mathf.Clamp(loadout.cooldownStep, 0, 3) << 1) | (Mathf.Clamp(loadout.unlockTiming, PawnRushLoadout.UnlockAtOnce, PawnRushLoadout.UnlockPawnThree) << 3) | (loadout.gaugeCheat ? 0 : 1 << 6)));
            w.Write((byte)(Mathf.Clamp(games0, 0, 3) | (Mathf.Clamp(games1, 0, 3) << 2)));
            for (int row = 0; row < PawnRushLoadout.Rows; row++)
                for (int slot = 0; slot < PawnRushLoadout.Slots; slot++)
                    w.Write((byte)Mathf.Clamp(loadout.Raw(row, slot), 0, 255));
            for (int row = 0; row < PawnRushLoadout.Rows; row++) w.Write((byte)Mathf.Clamp(loadout.stages[row], 1, 3));
            // R1251, the prayer: the results out of the draw (a bit each), the one always given, whose list and how he prays.
            for (int i = 0; i < PawnRushLoadout.PrayOutParts; i++) w.Write((byte)((loadout.prayOut >> (8 * i)) & 0xFF));
            w.Write((byte)(PawnRushPrayer.IndexOf(loadout.prayAlways) + 1));
            w.Write((byte)(Mathf.Clamp(loadout.praySide, PawnRushPrayer.SideAuto, PawnRushPrayer.SideAhead) | (loadout.prayCrawl ? 4 : 0) | (Mathf.Clamp(loadout.prayWay, 0, PawnRushLoadout.PickAtOnce) << 3)));
            return streams.Finish();
        }

        public static byte[] Prayer(ulong session, byte[] list) => ListOf(TypePrayer, session, list);

        static byte[] ListOf(byte type, ulong session, byte[] list)
        {
            var w = streams.Begin();
            w.Write(Magic);
            w.Write(type);
            w.Write(session);
            w.Write(list);
            return streams.Finish();
        }

        /// <summary>The list of a <see cref="TypePrayer"/> packet (null: not one, or another match's).</summary>
        public static byte[] ReadPrayer(byte[] bytes, ulong session) => ReadListOf(TypePrayer, bytes, session);

        static byte[] ReadListOf(byte type, byte[] bytes, ulong session)
        {
            if (bytes == null || bytes.Length <= HeaderBytes || bytes.Length > MaxBytes || TypeOf(bytes) != type || BitConverter.ToUInt64(bytes, 5) != session) return null;
            var list = new byte[bytes.Length - HeaderBytes];
            Buffer.BlockCopy(bytes, HeaderBytes, list, 0, list.Length);
            return list;
        }

        public static bool ReadLoadout(byte[] bytes, ulong session, out byte rev, PawnRushLoadout into) =>
            ReadLoadout(bytes, session, out rev, into, out _, out _);

        public static bool ReadLoadout(byte[] bytes, ulong session, out byte rev, PawnRushLoadout into, out int games0, out int games1)
        {
            rev = 0;
            games0 = games1 = 0;
            if (into == null || bytes == null || bytes.Length != LoadoutBytes) return false;
            var r = streams.Open(bytes);
            if (r.ReadUInt32() != Magic || r.ReadByte() != TypeLoadout || r.ReadUInt64() != session) return false;
            rev = r.ReadByte();
            int system = r.ReadByte();
            int flags = r.ReadByte();
            int count = (flags >> 2) & 3;
            int flags2 = r.ReadByte();
            int games = r.ReadByte();
            // (flags2 bits 0..6: bit 6 is the gauge cheat's "off", set by the game's own loadout since R965 - the mask
            // 0x3F refused every loadout the host sent; 12-05 review.)
            if (rev == 0 || system < PawnRushLoadout.One || system > PawnRushLoadout.Many || (flags & ~0x0F) != 0 || count < 1
                || (flags2 & ~0x7F) != 0 || (games & ~0x0F) != 0) return false;
            into.system = system;
            into.hostOnly = (flags & 1) != 0;
            into.supportOn = (flags & 2) == 0;
            into.slotCount = count;
            into.ultOn = (flags2 & 1) == 0;
            into.cooldownStep = (flags2 >> 1) & 3;
            into.unlockTiming = (flags2 >> 3) & 7;
            if (into.unlockTiming > PawnRushLoadout.UnlockPawnThree) into.unlockTiming = PawnRushLoadout.UnlockAtOnce;
            into.gaugeCheat = (flags2 & (1 << 6)) == 0;
            games0 = games & 3;
            games1 = (games >> 2) & 3;
            for (int row = 0; row < PawnRushLoadout.Rows; row++)
                for (int slot = 0; slot < PawnRushLoadout.Slots; slot++)
                    into.Set(row, slot, r.ReadByte());
            for (int row = 0; row < PawnRushLoadout.Rows; row++) into.SetStage(row, r.ReadByte());
            int prayOut = r.ReadByte() | (r.ReadByte() << 8) | (r.ReadByte() << 16) | (r.ReadByte() << 24), always = r.ReadByte(), pray = r.ReadByte();
            if (always > PawnRushPrayer.Count || (pray & ~31) != 0 || (pray >> 3) > PawnRushLoadout.PickAtOnce || (pray & 3) > PawnRushPrayer.SideAhead) return false;
            into.prayOut = prayOut & ((1 << PawnRushPrayer.Count) - 1);
            into.prayAlways = PawnRushPrayer.IdOf(always - 1);
            into.praySide = pray & 3;
            into.prayCrawl = (pray & 4) != 0;
            into.prayWay = pray >> 3;
            return true;
        }

        // JY-skill-lab: one change to the loadout, a client's to the host (TypeLoadoutAsk).
        public static byte[] LoadoutAsk(ulong session, byte seq, byte op, byte value)
        {
            var w = streams.Begin();
            w.Write(Magic);
            w.Write(TypeLoadoutAsk);
            w.Write(session);
            w.Write(seq);
            w.Write(op);
            w.Write(value);
            w.Write((byte)(seq ^ op ^ value ^ 0x5A));   // (told apart from the king's call by its length as well as its type)
            return streams.Finish();
        }

        public static bool ReadLoadoutAsk(byte[] bytes, ulong session, out byte seq, out byte op, out byte value)
        {
            seq = op = value = 0;
            if (bytes == null || bytes.Length != LoadoutAskBytes) return false;
            var r = streams.Open(bytes);
            if (r.ReadUInt32() != Magic || r.ReadByte() != TypeLoadoutAsk || r.ReadUInt64() != session) return false;
            seq = r.ReadByte();
            op = r.ReadByte();
            value = r.ReadByte();
            return r.ReadByte() == (byte)(seq ^ op ^ value ^ 0x5A) && seq != 0;
        }

        public static byte[] Dev(ulong session, string text)
        {
            byte[] payload = System.Text.Encoding.UTF8.GetBytes(text ?? "");
            if (payload.Length > MaxMatchText) return null;
            var w = streams.Begin();
            w.Write(Magic);
            w.Write(TypeDev);
            w.Write(session);
            w.Write((ushort)payload.Length);
            w.Write(payload);
            return streams.Finish();
        }

        public static bool ReadDev(byte[] bytes, ulong session, out string text)
        {
            text = null;
            if (bytes == null || bytes.Length < HeaderBytes + 2 || bytes.Length > HeaderBytes + 2 + MaxMatchText) return false;
            var r = streams.Open(bytes);
            if (r.ReadUInt32() != Magic || r.ReadByte() != TypeDev || r.ReadUInt64() != session) return false;
            int length = r.ReadUInt16();
            if (bytes.Length != HeaderBytes + 2 + length) return false;
            text = System.Text.Encoding.UTF8.GetString(r.ReadBytes(length));
            return true;
        }

        /// <summary>The packet's type (0 if it is not one of ours).</summary>
        public static byte TypeOf(byte[] bytes)
        {
            if (bytes == null || bytes.Length < HeaderBytes) return 0;
            uint magic = (uint)(bytes[0] | bytes[1] << 8 | bytes[2] << 16 | bytes[3] << 24);
            return magic == Magic ? bytes[4] : (byte)0;
        }

        static sbyte Signed(float value) => (sbyte)Mathf.Clamp(Mathf.RoundToInt(value * 127f), -127, 127);

        // ---------------------------------------------------------------- snapshot

        // The poses on their way to and from the wire's bytes (RagdollWire); every packet is made and read on the main thread.
        static readonly List<PoseWire> wireOut = new List<PoseWire>();
        static readonly SnapshotWire wireIn = new SnapshotWire();

        public static byte[] Snapshot(ulong session, uint tick, uint hostTimeMs, IReadOnlyList<RagdollPose> poses,
                                      double obstacleTime = 0d)
        {
            int count = Mathf.Min(poses.Count, MaxPawns);
            while (wireOut.Count < count) wireOut.Add(new PoseWire());
            for (int i = 0; i < count; i++) ToWire(poses[i], wireOut[i]);
            return RagdollWire.Snapshot(session, tick, hostTimeMs, obstacleTime, wireOut, count);
        }

        static void ToWire(RagdollPose pose, PoseWire w)
        {
            w.Id = pose.id;
            w.HipsX = WirePoint.ToFlat(pose.hips.x);
            w.HipsY = WirePoint.ToHeight(pose.hips.y);
            w.HipsZ = WirePoint.ToFlat(pose.hips.z);
            for (int b = 0; b < RagdollPawn.Count; b++) w.Rotations[b] = PackRotation(pose.rotations[b]);
            w.Flags = (byte)((pose.state & 3) | (pose.grounded ? 4 : 0) | (pose.grabbing ? 8 : 0) | (pose.snap ? 16 : 0)
                             | (pose.sprinting ? 32 : 0) | (pose.exhausted ? 64 : 0) | (pose.held ? 128 : 0));
            w.Stamina = (byte)Mathf.Clamp(Mathf.RoundToInt(pose.stamina * 255f), 0, 255);
            w.Escape = (byte)Mathf.Clamp(Mathf.RoundToInt(pose.escape * 255f), 0, 255);
            w.Hook = pose.hook;
            w.HookCharge = (byte)Mathf.Clamp(Mathf.RoundToInt(pose.hookCharge * 255f), 0, 255);
            w.HookX = WirePoint.ToFlat(pose.hookPoint.x);
            w.HookY = WirePoint.ToHeight(pose.hookPoint.y);
            w.HookZ = WirePoint.ToFlat(pose.hookPoint.z);
            w.Piece = pose.piece;
            // Its low 16 bits: a round trip is far shorter than the 65.5 s they span (RagdollWire.AckAge).
            w.Ack = (ushort)pose.ack;
        }

        public static bool ReadSnapshot(byte[] bytes, ulong session, RagdollSnapshot into)
        {
            if (into == null || !RagdollWire.ReadSnapshot(bytes, session, wireIn)) return false;
            for (int i = 0; i < wireIn.Count; i++)
            {
                var w = wireIn.At(i);
                var pose = into.At(i);
                pose.id = w.Id;
                pose.hips = new Vector3(WirePoint.FromFlat(w.HipsX), WirePoint.FromHeight(w.HipsY), WirePoint.FromFlat(w.HipsZ));
                for (int b = 0; b < RagdollPawn.Count; b++) pose.rotations[b] = UnpackRotation(w.Rotations[b]);
                pose.state = (byte)(w.Flags & 3);
                pose.grounded = (w.Flags & 4) != 0;
                pose.grabbing = (w.Flags & 8) != 0;
                pose.snap = (w.Flags & 16) != 0;
                pose.sprinting = (w.Flags & 32) != 0;
                pose.exhausted = (w.Flags & 64) != 0;
                pose.held = (w.Flags & 128) != 0;
                pose.stamina = w.Stamina / 255f;
                pose.escape = w.Escape / 255f;
                pose.hook = w.Hook;
                pose.hookCharge = w.HookCharge / 255f;
                pose.hookPoint = new Vector3(WirePoint.FromFlat(w.HookX), WirePoint.FromHeight(w.HookY), WirePoint.FromFlat(w.HookZ));
                pose.piece = w.Piece;
                pose.ack = w.Ack;
            }
            into.tick = wireIn.Tick;
            into.hostTimeMs = wireIn.HostTimeMs;
            into.obstacleTime = wireIn.ObstacleTime;
            into.count = wireIn.Count;
            return true;
        }

        // ---------------------------------------------------------------- match state

        /// <summary>
        /// Which sections are open and since when (PioneerCourse.Encode: short text, the shared clock's
        /// milliseconds). Sent by the host twice a second: an opening is final for the round, so repeating
        /// the whole list makes it arrive over an unreliable channel and reach late joiners. Null if too long.
        /// </summary>
        public static byte[] Match(ulong session, string text)
        {
            byte[] payload = System.Text.Encoding.UTF8.GetBytes(text ?? "");
            if (payload.Length > MaxMatchText) return null;
            var w = streams.Begin();
            w.Write(Magic);
            w.Write(TypeMatch);
            w.Write(session);
            w.Write((ushort)payload.Length);
            w.Write(payload);
            return streams.Finish();
        }

        public static bool ReadMatch(byte[] bytes, ulong session, out string text)
        {
            text = null;
            if (bytes == null || bytes.Length < MatchHeaderBytes || bytes.Length > MatchHeaderBytes + MaxMatchText) return false;
            var r = streams.Open(bytes);
            if (r.ReadUInt32() != Magic || r.ReadByte() != TypeMatch || r.ReadUInt64() != session) return false;
            int length = r.ReadUInt16();
            if (bytes.Length != MatchHeaderBytes + length) return false;
            try
            {
                text = new System.Text.UTF8Encoding(false, true).GetString(r.ReadBytes(length));
            }
            catch (ArgumentException)
            {
                return false;
            }
            return true;
        }

        // ---------------------------------------------------------------- quantisation (positions: WirePoint, Core)

        /// <summary>Smallest-three: 2 bits for the dropped component, 10 bits for each of the others.</summary>
        public static uint PackRotation(Quaternion q)
        {
            float x = q.x, y = q.y, z = q.z, w = q.w;
            float norm = Mathf.Sqrt(x * x + y * y + z * z + w * w);
            if (norm < 1e-6f || float.IsNaN(norm))
            {
                x = y = z = 0f;
                w = 1f;
            }
            else
            {
                x /= norm; y /= norm; z /= norm; w /= norm;
            }
            int largest = 0;
            float max = Mathf.Abs(x);
            if (Mathf.Abs(y) > max) { largest = 1; max = Mathf.Abs(y); }
            if (Mathf.Abs(z) > max) { largest = 2; max = Mathf.Abs(z); }
            if (Mathf.Abs(w) > max) { largest = 3; }
            float sign = largest == 0 ? x : largest == 1 ? y : largest == 2 ? z : w;
            if (sign < 0f) { x = -x; y = -y; z = -z; w = -w; }
            float a, b, c;
            switch (largest)
            {
                case 0: a = y; b = z; c = w; break;
                case 1: a = x; b = z; c = w; break;
                case 2: a = x; b = y; c = w; break;
                default: a = x; b = y; c = z; break;
            }
            return ((uint)largest << 30) | ((uint)Encode(a) << 20) | ((uint)Encode(b) << 10) | (uint)Encode(c);
        }

        public static Quaternion UnpackRotation(uint value)
        {
            int largest = (int)(value >> 30);
            float a = Decode((int)((value >> 20) & 1023));
            float b = Decode((int)((value >> 10) & 1023));
            float c = Decode((int)(value & 1023));
            float d = Mathf.Sqrt(Mathf.Max(0f, 1f - a * a - b * b - c * c));
            switch (largest)
            {
                case 0: return new Quaternion(d, a, b, c);
                case 1: return new Quaternion(a, d, b, c);
                case 2: return new Quaternion(a, b, d, c);
                default: return new Quaternion(a, b, c, d);
            }
        }

        static int Encode(float value) =>
            Mathf.Clamp(Mathf.RoundToInt((value / SmallestThreeRange * 0.5f + 0.5f) * 1023f), 0, 1023);

        static float Decode(int value) => (value / 1023f * 2f - 1f) * SmallestThreeRange;
    }
}
