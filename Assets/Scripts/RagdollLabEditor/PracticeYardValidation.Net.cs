using System;
using System.Collections.Generic;
using System.Globalization;
using ChessFight.Game;
using ChessFight.Gameplay;
using ChessFight.Network;
using UnityEngine;

namespace ChessFight.RagdollLab.Editor
{
    /// <summary>
    /// The practice yard's automatic check, the online yard (R895): YardNet with a carrier that keeps what is sent and
    /// hands in what the check gives it - no Steam, one PC. A second player is made up (number 2000): this PC simulates
    /// it from the keys the check sends in its name (it walks, gets on an eagle, flies), and what this PC sent
    /// meanwhile is kept; then the made-up player's PC "simulates" - the kept packets are played back to this PC, which
    /// must draw its own pawn, the other one and the eagle from them; then this PC takes over again, and the other
    /// player leaves. Two real PCs over Steam are not checked here (Docs/Network/VALIDATION.md R895).
    /// </summary>
    public static partial class PracticeYardValidation
    {
        sealed class FakeCarrier : IYardCarrier
        {
            public struct Packet { public ulong peer; public byte[] bytes; public bool reliable; public float at; }
            public ulong Self { get; set; } = 1000;
            public ulong Match { get; set; } = 7700;
            public ulong Owner { get; set; }
            public readonly List<ulong> In = new List<ulong>();
            public IReadOnlyList<ulong> Members => In;
            public string Name(ulong id) => "P" + id;
            public readonly List<Packet> Sent = new List<Packet>();
            public readonly Queue<Packet> Inbox = new Queue<Packet>();
            public void Send(ulong to, byte[] bytes, bool reliable) =>
                Sent.Add(new Packet { peer = to, bytes = (byte[])bytes.Clone(), reliable = reliable, at = Time.realtimeSinceStartup });
            public void Receive(Action<ulong, byte[]> deliver)
            {
                while (Inbox.Count > 0) { var p = Inbox.Dequeue(); deliver(p.peer, p.bytes); }
            }
        }

        const ulong Me = 1000, Other = 2000;
        static FakeCarrier fake;
        static uint fedSequence;
        static byte fedSkills, fedShoves;
        static int tapeFrom, tapeNext;
        static float tapeStart, replayStart, stepStart;
        static List<FakeCarrier.Packet> tape;
        static Vector3 otherFrom;

        static RagdollPawn OtherPawn => Yard != null && Yard.Net != null ? Yard.Net.PawnOfPlayer(Other) : null;

        // One packet of the other player's keys, as its PC would send them.
        static void Feed(Vector2 move, float camYaw, bool use = false, bool usePress = false, bool snow = false, bool shovePress = false,
                         PieceKind piece = PieceKind.Pawn, bool black = false, Vector3 aimPoint = default, bool hold = false)
        {
            if (fake == null) return;
            if (usePress) fedSkills++;
            if (shovePress) fedShoves++;
            var i = new YardInput { move = move, camYaw = camYaw, camPitch = 0f, use = use, skills = fedSkills, shoves = fedShoves, shoveHeld = hold, snow = snow, piece = piece, black = black, aimPoint = aimPoint };
            fake.Inbox.Enqueue(new FakeCarrier.Packet { peer = Other, bytes = (byte[])YardWire.Input(fake.Match, ++fedSequence, 0, i).Clone() });
        }

        static void Count(List<FakeCarrier.Packet> list, int from, out int players, out int bots, out int eagles, out int inputs, out int reliable)
        {
            players = bots = eagles = inputs = reliable = 0;
            var snap = new RagdollSnapshot();
            for (int n = from; n < list.Count; n++)
            {
                var p = list[n];
                if (p.reliable) reliable++;
                byte type = YardWire.TypeOf(p.bytes);
                if (type == YardWire.TypeInput) inputs++;
                else if (type == YardWire.TypeState) eagles++;
                else if (type == 0 && RagdollNetProtocol.ReadSnapshot(p.bytes, fake.Match, snap)) players++;
                else if (type == 0 && RagdollNetProtocol.ReadSnapshot(p.bytes, fake.Match ^ YardWire.BotSalt, snap)) bots++;
            }
        }

        static string M(float v) => v.ToString("0.00", CultureInfo.InvariantCulture);

        static void AddNetSteps()
        {
            AddSnowPacketSteps();   // R1159
            AddSnowmanPacketSteps();
            Add("the online yard: the packets", 0.2f, () =>
            {
                var sent = new YardInput { move = new Vector2(-0.5f, 1f), camYaw = 271.5f, camPitch = -23.25f, grab = true, sprint = true, use = true,
                                           jumps = 3, shoves = 250, skills = 7, abilities = 1, homes = 2, wheel = 252 };
                byte[] bytes = (byte[])YardWire.Input(42, 9, 1234, sent).Clone();
                bool ok = YardWire.ReadInput(bytes, 42, out uint seq, out uint at, out var got);
                Check("N1 a player's keys come out of the packet as they went in", ok && seq == 9 && at == 1234
                      && Mathf.Abs(got.move.x + 0.5f) < 0.01f && Mathf.Abs(got.move.y - 1f) < 0.01f && Mathf.Abs(got.camYaw - 271.5f) < 0.02f
                      && Mathf.Abs(got.camPitch + 23.25f) < 0.02f && got.grab && got.sprint && got.use && !got.shoveHeld
                      && got.jumps == 3 && got.shoves == 250 && got.skills == 7 && got.abilities == 1 && got.homes == 2 && got.wheel == 252,
                      ok ? "move " + V(got.move) + ", yaw " + M(got.camYaw) + ", pitch " + M(got.camPitch) : "not read");
                byte[] cut = new byte[bytes.Length - 1];
                Array.Copy(bytes, cut, cut.Length);
                Check("N2 a packet of another room, or cut short, is refused", !YardWire.ReadInput(bytes, 43, out _, out _, out _)
                      && !YardWire.ReadInput(cut, 42, out _, out _, out _), "");
                var one = new EagleNet { mode = 2, flags = EagleNet.Dive | EagleNet.Open, surges = 4, cries = 5, bumps = 6, settles = 7, catches = 300, misses = 12,
                                         dismount = 128, modeAge = 12.34f, carriedAge = 1.5f, pos = new Vector3(12.5f, 7.25f, -30.125f),
                                         velocity = new Vector3(3f, -2.5f, 11f), riderOffset = new Vector3(0.1f, 0.2f, -0.3f), yaw = 123.4f, speed = 11.2f,
                                         climb = -31f, vy = -4f, boost = 2f, lateral = -1.5f, turnRate = 88f, beatPhase = 17.75f, beatWeight = 0.5f,
                                         fold = 0.55f, reach = 0.25f, hover = 1f, effort = 0.75f, skim = 0.1f, drag = 0.9f, riderLean = 26f,
                                         riderArms = -72f, riderLook = -12f, riderDrop = 0.05f, rider = 76561198000000001UL, carried = 3 };
                var two = new EagleNet { mode = 0, settles = 9, catches = 2 };
                var into = new EagleNet[YardWire.MaxEagles];
                byte[] state = (byte[])YardWire.State(42, 77, 5555, new[] { one, two }, 2).Clone();
                bool read = YardWire.ReadState(state, 42, out uint tick, out uint hostMs, into, out int n);
                var a = into[0];
                Check("N3 the eagles come out of the packet as they went in (one on its perch travels short)", read && tick == 77 && hostMs == 5555 && n == 2
                      && a.mode == 2 && a.flags == one.flags && a.catches == 300 && a.misses == 12 && a.dismount == 128
                      && (a.pos - one.pos).magnitude < 0.001f && (a.velocity - one.velocity).magnitude < 0.02f && Mathf.Abs(a.yaw - one.yaw) < 0.02f
                      && Mathf.Abs(a.climb - one.climb) < 0.02f && Mathf.Abs(a.turnRate - one.turnRate) < 0.05f && Mathf.Abs(a.beatPhase - one.beatPhase) < 1e-4f
                      && Mathf.Abs(a.fold - one.fold) < 0.005f && Mathf.Abs(a.riderArms - one.riderArms) < 0.02f && Mathf.Abs(a.modeAge - one.modeAge) < 0.02f
                      && a.rider == one.rider && a.carried == 3 && into[1].Short && into[1].settles == 9 && into[1].catches == 2
                      && state.Length < 130 && !YardWire.ReadState(state, 41, out _, out _, into, out _),
                      read ? state.Length + " bytes for two, pos " + V(a.pos) + ", yaw " + M(a.yaw) : "not read");

                // This PC's own pawn away from the ring it was let off at, and the ring no longer takes it without the key
                // (it stands still through the online steps).
                YardEagle.AutoBoardForTest = false;
                Spawner.MoveTo(Spawner.StartPosition, Spawner.StartRotation);
                // A second player comes into the yard; this PC simulates.
                fake = new FakeCarrier { Owner = Me };
                fake.In.Add(Me);
                fake.In.Add(Other);
                fedSequence = 0;
                fedSkills = fedShoves = 0;
                Yard.Net.Carrier = fake;
            });
            Add("the online yard: a second player", 0.8f, () =>
            {
                var other = OtherPawn;
                Count(fake.Sent, 0, out int players, out int bots, out int eagles, out _, out _);
                Check("N4 another player of the room in the yard: its pawn is here and this PC simulates it",
                      Yard.Net.Online && Yard.Net.Authority && !Yard.Remote && Yard.Online && Yard.Net.Others == 1 && other != null
                      && !other.NetworkPuppet && !Pawn.NetworkPuppet && Yard.Seats.Count == 2 && Spawner.enabled,
                      "online " + Yard.Net.Online + ", others " + Yard.Net.Others + ", seats " + Yard.Seats.Count + ", pawn " + (other != null ? V(other.Hips.position) : "none"));
                Check("N5 it is sent the players, the bots and the eagles about 30 times a second", players >= 15 && players <= 34
                      && bots == players && eagles == players, players + " / " + bots + " / " + eagles + " in 0.8 s");
                otherFrom = other != null ? other.Hips.position : Vector3.zero;
                stepStart = Time.time;
            });
            // R896: the chess game for two, with the second player here (PracticeYardValidation.Duel.cs).
            AddChessSteps();
            // R967: the emotes with the second player here, this PC simulating (PracticeYardValidation.Emote.cs).
            AddNetEmoteSteps();
            // R1159: what the second player wants to be, and its snowball (PracticeYardValidation.Snow.cs).
            AddNetSnowSteps();
            // Its keys: forward with its camera looking back the way this yard's start faces (away from the spawn).
            Add("the online yard: the second player walks", 0f, () =>
            {
                var other = OtherPawn;
                Vector3 went = other != null ? Flat(other.Hips.position - otherFrom) : Vector3.zero;
                Vector3 way = Quaternion.Euler(0f, WalkYaw, 0f) * Vector3.forward;
                Check("N6 its keys move its pawn here (forward by its own camera)", went.magnitude > 1.5f && Vector3.Dot(went.normalized, way) > 0.8f
                      && Yard.Net.InputsHeard > 30, M(went.magnitude) + " m, " + M(Vector3.Dot(went.normalized, way)) + " along its view, " + Yard.Net.InputsHeard + " packets heard");
                Check("N7 this PC's own pawn kept its own keys meanwhile", Spawner.enabled && Yard.Ridden == null, "");
                // Into the platform perch's ring.
                var e = Eagle(1);
                other.GetComponent<RagdollDriver>().Teleport(e.RingCentre, Quaternion.Euler(0f, e.Perch.yaw + 180f, 0f));
                stepStart = Time.time;
            }, () => { Feed(new Vector2(0f, 1f), WalkYaw); return Time.time - stepStart > 1.6f; }, 4f);
            Add("the online yard: the second player takes an eagle", 0f, () =>
            {
                var e = Eagle(1);
                Check("N8 its use key in the ring gets it on the eagle (not this PC's pawn)", e.Rider == OtherPawn && e.Rider != null && Yard.Ridden == null
                      && !PracticeYardHud.Riding && Spawner.enabled && Yard.Rides(OtherPawn),
                      "rider " + (e.Rider != null ? e.Rider.name : "none") + ", mode " + e.Now + ", local riding " + PracticeYardHud.Riding);
                tapeFrom = fake.Sent.Count;
                tapeStart = Time.realtimeSinceStartup;
                stepStart = Time.time;
                for (int i = 0; i < Yard.Bots.Count; i++) Yard.Bots.PinForTest(i, new Vector3(11f + 2f * i, 0.3f, 2f), 200f, TapeSeconds + 2f);   // out of the snow (SnowmanForTape)
                PinForBuryTape(TapeSeconds + 2f);   // but for one
            }, () =>
            {
                // Still for a moment, then the key (a press, then held).
                bool press = Time.time - stepStart > 0.5f;
                Feed(Vector2.zero, 0f, press, press && Time.time - stepStart < 0.55f);
                return Eagle(1).Rider != null;
            }, 6f);
            Add("the online yard: the second player flies", 0f, () =>
            {
                var e = Eagle(1);
                var other = OtherPawn;
                float away = (e.Position - e.Home).magnitude, seated = other != null ? (other.Hips.position - e.Position).magnitude : 99f;
                Check("N9 it flies the eagle by its keys from where it is", e.Now == YardEagle.Mode.Flying && away > 5f && seated < 1.6f,
                      e.Now + ", " + M(away) + " m from the perch, the rider " + M(seated) + " m from the eagle's middle");
                // What this PC sent while it flew is the tape; now the other player's PC simulates.
                tape = fake.Sent.GetRange(tapeFrom, fake.Sent.Count - tapeFrom);
                tape.RemoveAll(p => (p.reliable && YardWire.TypeOf(p.bytes) != YardWire.TypeSnow) || p.peer != Other);
                tapeFrom = fake.Sent.Count;
                BeginSnowReplay();   // R1159: this PC's pawn turned black, threw a snowball and made a snowman meanwhile
                BeginSnowmanReplay();
                BeginBuryReplay();
                fake.Owner = Other;
                tapeNext = 0;
                replayStart = Time.realtimeSinceStartup + 0.1f;
            }, () =>
            {
                // Off it flies, then holds back to a hover for as long as the tape still runs.
                Feed(new Vector2(0f, Time.time - stepStart < 4.5f ? 1f : -1f), Eagle(1).Perch.yaw);
                SnowForTape(Time.time - stepStart);
                SnowmanForTape(Time.time - stepStart);
                BuryForTape(Time.time - stepStart);
                return Eagle(1).Now == YardEagle.Mode.Flying && Time.time - stepStart > TapeSeconds;
            }, TapeSeconds + 4.5f);
            Add("the online yard: another PC simulates", 0f, () =>
            {
                var e = Eagle(1);
                Count(fake.Sent, tapeFrom, out int players, out _, out _, out int inputs, out int reliable);
                // Where the tape's newest eagle and this PC's own pawn were.
                var into = new EagleNet[YardWire.MaxEagles];
                var snap = new RagdollSnapshot();
                Vector3 eagleAt = Vector3.zero, mineAt = Vector3.zero;
                bool flying = false;
                for (int n = 0; n < tapeNext && n < tape.Count; n++)
                {
                    if (YardWire.ReadState(tape[n].bytes, fake.Match, out _, out _, into, out int count) && count > 1) { eagleAt = into[1].pos; flying = into[1].mode == (byte)YardEagle.Mode.Flying; }
                    else if (RagdollNetProtocol.ReadSnapshot(tape[n].bytes, fake.Match, snap))
                        for (int k = 0; k < snap.count; k++) if (snap.At(k).id == Me) mineAt = snap.At(k).hips;
                }
                Check("N10 with another PC simulating, this one only draws: its pawn's keys are off and travel instead",
                      Yard.Remote && !Yard.Net.Authority && Pawn.NetworkPuppet && !Spawner.enabled && OtherPawn != null && OtherPawn.NetworkPuppet
                      && inputs > 60 && reliable >= 3,
                      "remote " + Yard.Remote + ", puppet " + Pawn.NetworkPuppet + ", " + inputs + " key packets sent, " + reliable + " hand-over packets");
                Check("N11 the eagle is drawn from the packets, flying, its rider on it", Yard.Net.SnapshotsHeard > 40 && flying && e.Now == YardEagle.Mode.Flying
                      && e.Rider == OtherPawn && (e.Position - eagleAt).magnitude < 4f && (OtherPawn.Hips.position - e.Position).magnitude < 1.6f,
                      Yard.Net.SnapshotsHeard + " snapshots heard, eagle " + e.Now + " at " + V(e.Position) + ", the packets' newest " + V(eagleAt)
                      + ", delay " + M((float)Yard.Net.DelayMs) + " ms");
                Check("N12 this PC's own pawn is drawn where the simulating PC has it", (Pawn.Hips.position - mineAt).magnitude < 0.6f,
                      "hips " + V(Pawn.Hips.position) + ", the packets' " + V(mineAt));
                CheckSnowReplay();   // R1159
                CheckSnowmanReplay();
                CheckBuryReplay();
                // (R967: this PC simulates again after the emotes' remote steps, AddRemoteEmoteSteps.)
            }, () =>
            {
                // The tape, at the pace it was recorded.
                float t = Time.realtimeSinceStartup - replayStart;
                WatchSnowReplay();
                WatchSnowmanReplay();
                WatchBuryReplay();
                while (tapeNext < tape.Count && tape[tapeNext].at - tapeStart <= t)
                {
                    fake.Inbox.Enqueue(new FakeCarrier.Packet { peer = Other, bytes = tape[tapeNext].bytes });
                    tapeNext++;
                }
                return tapeNext >= tape.Count - 6 && tape.Count > 60;
            }, TapeSeconds + 7f);
            AddRemoteRideSteps();   // R1135
            // R967: an emote told by the simulating PC, and this PC's key as an ask; the last step hands the yard back.
            AddRemoteEmoteSteps();
            Add("the online yard: this PC simulates again", 0.6f, () =>
            {
                var e = Eagle(1);
                var seat = Yard.SeatOf(OtherPawn);
                Check("N13 taking over, everything carries on from where it was drawn", !Yard.Remote && Yard.Net.Authority && !Pawn.NetworkPuppet && Spawner.enabled
                      && OtherPawn != null && !OtherPawn.NetworkPuppet && e.Rider == OtherPawn && seat != null && seat.Ridden == e
                      && (e.Now == YardEagle.Mode.Flying || e.Now == YardEagle.Mode.Returning),
                      "remote " + Yard.Remote + ", puppet " + Pawn.NetworkPuppet + ", eagle " + e.Now + ", rider " + (e.Rider != null ? "on" : "off"));
                CheckSnowmanKept();   // R1159 2
                // The other player leaves the yard.
                fake.In.Remove(Other);
            });
            Add("the online yard: alone again", 0.6f, () =>
            {
                var e = Eagle(1);
                Check("N14 the other player gone: its pawn is gone, its eagle flies home empty, the yard is the offline one",
                      !Yard.Net.Online && !Yard.Online && !Yard.Remote && Yard.Net.Others == 0 && Yard.Seats.Count == 1 && e.Rider == null
                      && e.Now != YardEagle.Mode.Flying && Spawner.enabled && !Pawn.NetworkPuppet,
                      "online " + Yard.Net.Online + ", seats " + Yard.Seats.Count + ", eagle " + e.Now);
                Yard.Net.Carrier = null;
                fake = null;
                tape = null;
                PracticeYard.GiveBack();
            });
        }

        // The way the made-up player walks: the way the yard's start faces.
        static float WalkYaw => Spawner != null ? Spawner.StartRotation.eulerAngles.y : 0f;
    }
}
