// R1168: Steam's voice and peer-to-peer messages for the simulated voice sessions (SessionFlowTests, "R1168 mock voice").
// The sound is made up here: no microphone is opened. Does NOT validate Steam's recording, codec or network.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;

namespace Steamworks
{
    public enum EVoiceResult { k_EVoiceResultOK, k_EVoiceResultNotInitialized, k_EVoiceResultNotRecording, k_EVoiceResultNoData, k_EVoiceResultBufferTooSmall, k_EVoiceResultDataCorrupted, k_EVoiceResultRestricted }
    public enum ESteamNetworkingConnectionState { k_ESteamNetworkingConnectionState_None, k_ESteamNetworkingConnectionState_Connected }
    public struct SteamNetConnectionInfo_t { public int m_nFlags; }
    public struct SteamNetConnectionRealTimeStatus_t { public int m_nPing, m_cbPendingUnreliable; public long m_usecQueueTime; public float m_flConnectionQualityRemote; }
    public struct SteamNetworkingIdentity { ulong id; public void SetSteamID64(ulong value) => id = value; public ulong GetSteamID64() => id; }
    public struct SteamNetworkingMessagesSessionRequest_t { public SteamNetworkingIdentity m_identityRemote; }
    public struct SteamNetworkingMessage_t
    {
        public IntPtr m_pData; public int m_cbSize; public SteamNetworkingIdentity m_identityPeer;
        public static SteamNetworkingMessage_t FromIntPtr(IntPtr pointer) => FakeVoice.Open[pointer];
        public static void Release(IntPtr pointer) { Marshal.FreeHGlobal(pointer); if (!FakeVoice.Open.Remove(pointer)) throw new Exception("a message released twice"); }
    }

    /// <summary>One user's microphone. The sound is cut into frames of 20 ms numbered on the one clock everyone shares, so a
    /// test knows of every frame who said it and when. Steam hands them out in pieces (its size is not documented: PieceMs).</summary>
    public sealed class FakeMic
    {
        public const double Frame = .02;
        public const int FrameBytes = 32;
        public double PieceMs = 20;
        // How loud the frame of that number is (root mean square, 0..1).
        public Func<int, double> Loud = _ => .1;
        public bool Restricted;     // the account may not use voice
        public bool Missing;        // nothing is plugged in
        public bool DropsSilence;   // "There may be no data at all during long periods of silence"
        // "the system will keep recording for a little bit after this function is called"
        public double Tail = .2;
        // Opened anew it gives nothing of the first moment (R1193).
        public double Opens;
        public bool On;
        public int Starts, Stops;
        double from = -1, until;
        int next;
        readonly List<int> ready = new List<int>();

        static double Now => UnityEngine.Time.realtimeSinceStartup;
        public void Start() { Starts++; if (!On) { Fill(); if (from < 0) { next = (int)Math.Ceiling((Now + Opens) / Frame - 1e-6); from = Now; } } On = true; until = double.MaxValue; }
        public void Stop() { Stops++; if (On) until = Now + Tail; On = false; }
        void Fill()
        {
            if (from < 0 || Missing) return;
            int whole = (int)Math.Floor(Math.Min(Now, until) / Frame + 1e-6), piece = Math.Max(1, (int)Math.Round(PieceMs / 1000 / Frame));
            bool over = !On && Now >= until;
            while (next + piece <= whole || (over && next < whole))
                for (int i = 0; i < piece && next < whole; i++, next++) if (!DropsSilence || Loud(next) > 0) ready.Add(next);
            if (over) from = -1;
        }
        public EVoiceResult Available(out uint size)
        {
            size = 0;
            if (Restricted) return EVoiceResult.k_EVoiceResultRestricted;
            Fill();
            if (ready.Count > 0) { size = (uint)(ready.Count * FrameBytes); return EVoiceResult.k_EVoiceResultOK; }
            return On || from >= 0 ? EVoiceResult.k_EVoiceResultNoData : EVoiceResult.k_EVoiceResultNotRecording;
        }
        public EVoiceResult Take(byte[] into, uint size, out uint written)
        {
            written = 0;
            var state = Available(out uint need);
            if (state != EVoiceResult.k_EVoiceResultOK) return state;
            // Nothing is taken: it is all still there the next time.
            if (need > size) return EVoiceResult.k_EVoiceResultBufferTooSmall;
            for (int i = 0; i < ready.Count; i++)
            {
                int at = i * FrameBytes;
                Array.Clear(into, at, FrameBytes);
                into[at] = 0xA7;
                BitConverter.GetBytes(FakeSteam.User).CopyTo(into, at + 1);
                BitConverter.GetBytes(ready[i]).CopyTo(into, at + 9);
                BitConverter.GetBytes((float)Loud(ready[i])).CopyTo(into, at + 13);
            }
            written = need;
            ready.Clear();
            return EVoiceResult.k_EVoiceResultOK;
        }
    }

    public static class FakeVoice
    {
        sealed class Mail { public ulong From; public int Channel; public byte[] Data; public double At; public long Order; public bool Held; }
        static readonly Dictionary<ulong, FakeMic> mics = new Dictionary<ulong, FakeMic>();
        static readonly Dictionary<ulong, List<Mail>> boxes = new Dictionary<ulong, List<Mail>>();
        // Who has said yes to whose messages, and when each last asked.
        static readonly HashSet<(ulong me, ulong other)> accepted = new HashSet<(ulong, ulong)>();
        static readonly Dictionary<(ulong me, ulong other), double> asked = new Dictionary<(ulong, ulong), double>();
        // R1183: what this side offered in its session with the other (FakeSteam.Ice), taken as it opened or accepted it and kept
        // while the session lasts, as Valve's own source does. The two go straight only where neither offered relays alone.
        public static readonly Dictionary<(ulong me, ulong other), int> Offers = new Dictionary<(ulong, ulong), int>();
        public static readonly Dictionary<IntPtr, SteamNetworkingMessage_t> Open = new Dictionary<IntPtr, SteamNetworkingMessage_t>();
        // The frames of the piece decompressed last: who said them, their numbers.
        public static readonly List<(ulong who, int frame)> Decoded = new List<(ulong, int)>();
        public static Random Dice = new Random(1);
        public static double Delay = .03, Jitter, Loss;
        // Every packet sent, lost ones too.
        public static Action<ulong, ulong, byte[]> Sent;
        // R1183: what the last one was sent with, and what Steam answers.
        public static int SentFlags, SentChannel;
        public static EResult Answer = EResult.k_EResultOK;
        static long order;

        static double Now => UnityEngine.Time.realtimeSinceStartup;
        public static void Reset()
        {
            mics.Clear(); boxes.Clear(); accepted.Clear(); asked.Clear(); Offers.Clear(); Decoded.Clear(); Sent = null; Answer = EResult.k_EResultOK; Dice = new Random(1); Delay = .03; Jitter = Loss = 0;
            foreach (var p in Open.Keys.ToArray()) SteamNetworkingMessage_t.Release(p);
        }
        public static FakeMic Mic(ulong user) { if (!mics.TryGetValue(user, out var mic)) mics[user] = mic = new FakeMic(); return mic; }
        static List<Mail> Box(ulong user) { if (!boxes.TryGetValue(user, out var box)) boxes[user] = box = new List<Mail>(); return box; }
        // CloseSessionWithUser: what was on its way between the two is gone, and each has to say yes again.
        public static void Close(ulong a, ulong b) { accepted.Remove((a, b)); accepted.Remove((b, a)); Offers.Remove((a, b)); Offers.Remove((b, a)); Box(a).RemoveAll(m => m.From == b); Box(b).RemoveAll(m => m.From == a); }
        public static void Accept(ulong me, ulong other) { if (accepted.Add((me, other))) Offers[(me, other)] = FakeSteam.Ice(me); foreach (var m in Box(me)) if (m.From == other) m.Held = false; }

        public static void Send(ulong to, byte[] data, int channel)
        {
            ulong from = FakeSteam.User;
            Sent?.Invoke(from, to, data);
            // Writing to someone is a yes to them.
            Accept(from, to);
            if (Dice.NextDouble() < Loss) return;
            bool yes = accepted.Contains((to, from));
            Box(to).Add(new Mail { From = from, Channel = channel, Data = data, At = Now + Delay + Dice.NextDouble() * Jitter, Order = order++, Held = !yes });
            if (yes || (asked.TryGetValue((to, from), out double at) && Now - at < 1)) return;
            asked[(to, from)] = Now;
            var who = new SteamNetworkingIdentity(); who.SetSteamID64(from);
            FakeSteam.Enqueue(to, () => FakeSteam.Raise(to, new SteamNetworkingMessagesSessionRequest_t { m_identityRemote = who }));
        }
        public static int Receive(int channel, IntPtr[] into, int max)
        {
            var box = Box(FakeSteam.User);
            // A session nobody accepts is given up after a while, with what was sent in it.
            box.RemoveAll(m => m.Held && Now - m.At > 10);
            var due = box.Where(m => m.Channel == channel && !m.Held && m.At <= Now).OrderBy(m => m.At).ThenBy(m => m.Order).Take(max).ToList();
            for (int i = 0; i < due.Count; i++)
            {
                box.Remove(due[i]);
                var p = Marshal.AllocHGlobal(due[i].Data.Length);
                Marshal.Copy(due[i].Data, 0, p, due[i].Data.Length);
                var peer = new SteamNetworkingIdentity(); peer.SetSteamID64(due[i].From);
                Open[p] = new SteamNetworkingMessage_t { m_pData = p, m_cbSize = due[i].Data.Length, m_identityPeer = peer };
                into[i] = p;
            }
            return due.Count;
        }

        // Each frame as a square wave of 200 Hz: a voice with a pitch, whose root mean square is how loud it was said.
        public static EVoiceResult Decompress(byte[] voice, uint size, byte[] into, uint room, out uint written, uint rate)
        {
            written = 0;
            Decoded.Clear();
            int frames = (int)size / FakeMic.FrameBytes, samples = (int)(rate / 50);
            if (frames == 0 || size % FakeMic.FrameBytes != 0) return EVoiceResult.k_EVoiceResultDataCorrupted;
            uint need = (uint)(frames * samples * 2);
            if (need > room) { written = need; return EVoiceResult.k_EVoiceResultBufferTooSmall; }
            for (int f = 0; f < frames; f++)
            {
                int at = f * FakeMic.FrameBytes;
                if (voice[at] != 0xA7) return EVoiceResult.k_EVoiceResultDataCorrupted;
                Decoded.Add((BitConverter.ToUInt64(voice, at + 1), BitConverter.ToInt32(voice, at + 9)));
                short level = (short)Math.Min(32767, BitConverter.ToSingle(voice, at + 13) * 32768);
                for (int i = 0; i < samples; i++)
                {
                    int o = (f * samples + i) * 2;
                    short v = (f * samples + i) * 400L / rate % 2 == 0 ? level : (short)-level;
                    into[o] = (byte)v; into[o + 1] = (byte)(v >> 8);
                }
            }
            written = need;
            return EVoiceResult.k_EVoiceResultOK;
        }
    }

    public static class SteamNetworkingMessages
    {
        public static bool AcceptSessionWithUser(ref SteamNetworkingIdentity id) { FakeVoice.Accept(FakeSteam.User, id.GetSteamID64()); return true; }
        public static EResult SendMessageToUser(ref SteamNetworkingIdentity id, IntPtr data, uint size, int flags, int channel)
        {
            var bytes = new byte[size];
            Marshal.Copy(data, bytes, 0, (int)size);
            FakeVoice.SentFlags = flags; FakeVoice.SentChannel = channel;
            FakeVoice.Send(id.GetSteamID64(), bytes, channel);
            return FakeVoice.Answer;
        }
        public static int ReceiveMessagesOnChannel(int channel, IntPtr[] into, int max) => FakeVoice.Receive(channel, into, max);
        public static ESteamNetworkingConnectionState GetSessionConnectionInfo(ref SteamNetworkingIdentity id, out SteamNetConnectionInfo_t info, out SteamNetConnectionRealTimeStatus_t status)
        {
            // R1183: a session both have said yes to is up; straight where neither keeps to relays.
            info = default; status = default; ulong me = FakeSteam.User, other = id.GetSteamID64();
            if (!FakeVoice.Offers.TryGetValue((me, other), out int mine) || !FakeVoice.Offers.TryGetValue((other, me), out int theirs)) return ESteamNetworkingConnectionState.k_ESteamNetworkingConnectionState_None;
            info.m_nFlags = mine == 0 || theirs == 0 ? Constants.k_nSteamNetworkConnectionInfoFlags_Relayed : 0; status.m_nPing = 12;
            return ESteamNetworkingConnectionState.k_ESteamNetworkingConnectionState_Connected;
        }
    }
}
