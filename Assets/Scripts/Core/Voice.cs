using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace ChessFight.Network
{
    // Voice chat (Docs/Architecture/UI.md "음성 채팅", R131): two channels as in Overwatch. The party
    // channel is everyone in my party, in the lobby and in a match; the team channel is everyone on
    // my team in the match room. These two are the real voice, at the same loudness wherever they stand.
    // R1193: and All, everybody else in the match, who hears the piece's voice instead (PieceVoice.cs). No voice is ever
    // sent on it, only readings of one (TalkWire).
    public enum VoiceChannel : byte { Party = 0, Team = 1, All = 2 }

    // One voice packet: "CFV1", the channel it was spoken on, the speaker's microphone gain in percent
    // (the receiver applies it: Steam has no gain of its own), a sequence number, then Steam's
    // compressed voice as GetVoice returned it.
    public static class VoiceWire
    {
        public const uint Magic = 0x43465631;   // "CFV1"
        public const int HeaderBytes = 4 + 1 + 1 + 2;
        // Steam's voice packets are a few hundred bytes; anything far bigger is not ours.
        public const int MaxPayload = 8 * 1024;
        // The SteamNetworkingMessages channel: 31 capsule motion, 32 lab, 33 sword fight, 34 Pawn Rush.
        public const int SteamChannel = 40;
        // In percent. R1193: a quiet microphone needs thirty times as much and more (MicLevel).
        public const int MaxGain = 6400;

        // In its one byte: percent up to 200 as ever, past that steps of half a decibel (a build from before reads them as 200).
        static byte GainByte(int percent)
        {
            percent = Math.Max(0, Math.Min(MaxGain, percent));
            return (byte)(percent <= 200 ? percent : 200 + Math.Round(11 * Math.Log(percent / 200.0, 2)));
        }

        static int GainOf(byte b) => b <= 200 ? b : (int)Math.Round(200 * Math.Pow(2, (b - 200) / 11.0));

        public static byte[] Encode(VoiceChannel channel, int gainPercent, ushort sequence, byte[] payload, int length)
        {
            var b = new byte[HeaderBytes + Math.Max(0, Math.Min(length, Math.Min(MaxPayload, payload?.Length ?? 0)))];
            Encode(b, channel, gainPercent, sequence, payload, length);
            return b;
        }

        // The same into a buffer that is used again (HeaderBytes + MaxPayload holds any); how many bytes of it.
        public static int Encode(byte[] b, VoiceChannel channel, int gainPercent, ushort sequence, byte[] payload, int length)
        {
            length = Math.Max(0, Math.Min(length, Math.Min(Math.Min(MaxPayload, b.Length - HeaderBytes), payload?.Length ?? 0)));
            unchecked { b[0] = (byte)Magic; b[1] = (byte)(Magic >> 8); b[2] = (byte)(Magic >> 16); b[3] = (byte)(Magic >> 24); }
            b[4] = (byte)channel;
            b[5] = GainByte(gainPercent);
            b[6] = (byte)sequence; b[7] = (byte)(sequence >> 8);
            if (length > 0) Array.Copy(payload, 0, b, HeaderBytes, length);
            return HeaderBytes + length;
        }

        // False for anything that is not a voice packet: another magic, an unknown channel, no voice.
        public static bool TryDecode(byte[] b, int length, out VoiceChannel channel, out int gainPercent, out ushort sequence,
                                     out int payloadOffset, out int payloadLength)
        {
            channel = VoiceChannel.Party; gainPercent = 100; sequence = 0; payloadOffset = HeaderBytes; payloadLength = 0;
            if (b == null) return false;
            length = Math.Min(length, b.Length);
            if (length <= HeaderBytes || length > HeaderBytes + MaxPayload) return false;
            uint magic = b[0] | (uint)b[1] << 8 | (uint)b[2] << 16 | (uint)b[3] << 24;
            if (magic != Magic || b[4] > (byte)VoiceChannel.Team) return false;
            channel = (VoiceChannel)b[4];
            gainPercent = GainOf(b[5]);
            sequence = (ushort)(b[6] | b[7] << 8);
            payloadLength = length - HeaderBytes;
            return true;
        }

        // Unreliable packets can come out of order; an older one is dropped (wrapping at 65536).
        public static bool Newer(ushort next, ushort last) => (short)(next - last) > 0;
    }

    // R1193: what goes to everybody outside my party and team in place of my voice: "CFT1", the voice packets' own number, then
    // a reading (TalkReading, two bytes) for every 10 ms. Builds from before it drop it unread.
    public static class TalkWire
    {
        public const uint Magic = 0x43465431;   // "CFT1"
        public const int HeaderBytes = 4 + 2, MaxReadings = 100;   // a second: longer is the sound of a stall, too old to be worth saying

        public static int Encode(byte[] b, ushort sequence, TalkReading[] talk, int count)
        {
            count = Math.Max(0, Math.Min(count, Math.Min(MaxReadings, talk?.Length ?? 0)));
            unchecked { b[0] = (byte)Magic; b[1] = (byte)(Magic >> 8); b[2] = (byte)(Magic >> 16); b[3] = (byte)(Magic >> 24); }
            b[4] = (byte)sequence; b[5] = (byte)(sequence >> 8);
            for (int i = 0; i < count; i++) { b[HeaderBytes + 2 * i] = (byte)talk[i].Bits; b[HeaderBytes + 2 * i + 1] = (byte)(talk[i].Bits >> 8); }
            return HeaderBytes + 2 * count;
        }

        // `into` holds MaxReadings.
        public static bool TryDecode(byte[] b, int length, out ushort sequence, TalkReading[] into, out int count)
        {
            sequence = 0; count = 0;
            if (b == null || length < HeaderBytes || length > b.Length || length > HeaderBytes + 2 * MaxReadings || (length - HeaderBytes) % 2 != 0) return false;
            if ((b[0] | (uint)b[1] << 8 | (uint)b[2] << 16 | (uint)b[3] << 24) != Magic) return false;
            sequence = (ushort)(b[4] | b[5] << 8);
            count = (length - HeaderBytes) / 2;
            for (int i = 0; i < count; i++) into[i] = new TalkReading((ushort)(b[HeaderBytes + 2 * i] | b[HeaderBytes + 2 * i + 1] << 8));
            return true;
        }
    }

    // R1193: what somebody is saying, for the bubble over their piece: "CFB1", bits, which of their utterances, the words in
    // UTF-8 with the swears already covered (SpeechFilter). Sent again as more words are known, reliably, on the voice's own
    // Steam channel; VoiceWire reads it as no voice packet, and so do older builds.
    public static class BubbleWire
    {
        public const uint Magic = 0x43464231;   // "CFB1"
        public const int HeaderBytes = 4 + 1 + 2, MaxLetters = 80, MaxBytes = HeaderBytes + 4 * MaxLetters;

        public static int Encode(byte[] b, ushort number, bool last, bool shout, string text)
        {
            unchecked { b[0] = (byte)Magic; b[1] = (byte)(Magic >> 8); b[2] = (byte)(Magic >> 16); b[3] = (byte)(Magic >> 24); }
            b[4] = (byte)((last ? 1 : 0) | (shout ? 2 : 0));
            b[5] = (byte)number; b[6] = (byte)(number >> 8);
            text = Clean(text);
            return HeaderBytes + System.Text.Encoding.UTF8.GetBytes(text, 0, text.Length, b, HeaderBytes);
        }

        public static bool TryDecode(byte[] b, int length, out ushort number, out bool last, out bool shout, out string text)
        {
            number = 0; last = shout = false; text = "";
            if (b == null || length < HeaderBytes || length > MaxBytes || length > b.Length) return false;
            if ((b[0] | (uint)b[1] << 8 | (uint)b[2] << 16 | (uint)b[3] << 24) != Magic) return false;
            last = (b[4] & 1) != 0;
            shout = (b[4] & 2) != 0;
            number = (ushort)(b[5] | b[6] << 8);
            text = Clean(System.Text.Encoding.UTF8.GetString(b, HeaderBytes, length - HeaderBytes));
            return true;
        }

        // One line of ordinary characters, the end of it when it is too long (what was said last matters most).
        public static string Clean(string text)
        {
            if (string.IsNullOrEmpty(text)) return "";
            var line = new System.Text.StringBuilder(Math.Min(text.Length, 4 * MaxLetters));
            foreach (char c in text)
                if (char.IsWhiteSpace(c)) { if (line.Length > 0 && line[line.Length - 1] != ' ') line.Append(' '); }
                else if (!char.IsControl(c) && !char.IsSurrogate(c) && char.GetUnicodeCategory(c) != UnicodeCategory.Format) line.Append(c);
            if (line.Length > MaxLetters) line.Remove(0, line.Length - MaxLetters + 1).Insert(0, '…');
            return line.ToString().TrimEnd();
        }
    }

    public static class VoiceRules
    {
        public static string Label(VoiceChannel channel) => channel == VoiceChannel.Party ? "파티" : channel == VoiceChannel.Team ? "팀" : "전체";

        // Where my voice goes when nobody picked: the party while someone else is in it, otherwise the
        // whole team (the user's rule, 10-13: "초기값은 팀 전체, 파티가 있으면 자동으로 파티").
        public static VoiceChannel Default(bool partyHasOthers) => partyHasOthers ? VoiceChannel.Party : VoiceChannel.Team;

        // The channel my voice really goes to: the pick (else the default) when it can be used, the
        // other one when only that can, nothing when neither can.
        public static VoiceChannel? Resolve(VoiceChannel? picked, bool partyUsable, bool teamUsable, bool partyHasOthers)
        {
            var want = picked ?? Default(partyHasOthers);
            if (Usable(want, partyUsable, teamUsable)) return want;
            var other = want == VoiceChannel.Party ? VoiceChannel.Team : VoiceChannel.Party;
            if (Usable(other, partyUsable, teamUsable)) return other;
            return null;
        }

        static bool Usable(VoiceChannel c, bool party, bool team) => c == VoiceChannel.Party ? party : team;

        // Whether a packet that arrived is played: party voice from someone in my party while I am in
        // the party channel, team voice from a teammate in my match while I am in the team channel.
        // R1193: All from anyone in the same match while I have it on.
        public static bool Hear(VoiceChannel channel, bool senderInParty, bool senderTeammate, bool listenParty, bool listenTeam,
                                bool senderHere = false, bool listenAll = false) =>
            channel == VoiceChannel.Party ? senderInParty && listenParty
            : channel == VoiceChannel.Team ? senderTeammate && listenTeam
            : senderHere && listenAll;
    }

    // The meters and the voice-activated mode read loudness on one scale: 0 at -60 dBFS and below,
    // 1 at full scale, so ordinary speech sits around the middle.
    public static class VoiceLevel
    {
        public const double FloorDb = -60;

        public static float FromRms(double rms)
        {
            if (!(rms > 0)) return 0f;
            double db = 20 * Math.Log10(rms);
            return (float)Math.Max(0, Math.Min(1, (db - FloorDb) / -FloorDb));
        }

        // Root mean square of little-endian 16-bit PCM, 0..1.
        public static double Rms(byte[] pcm16, int bytes)
        {
            if (pcm16 == null) return 0;
            int n = Math.Min(bytes, pcm16.Length) / 2;
            if (n <= 0) return 0;
            double sum = 0;
            for (int i = 0; i < n; i++)
            {
                double s = (short)(pcm16[2 * i] | pcm16[2 * i + 1] << 8) / 32768.0;
                sum += s * s;
            }
            return Math.Sqrt(sum / n);
        }
    }

    // The voice-activated mode (음성 감지): open when the level reaches the threshold, and held
    // open a moment after it drops, so the ends of words are not clipped.
    public sealed class VoiceGate
    {
        public const double Hold = .35;
        // R1168: once open it stays open down to this much under the threshold (5 dB), so that a voice about as loud as
        // the threshold does not break up.
        public const float Slack = .08f;
        double openUntil = double.NegativeInfinity;

        public bool Open { get; private set; }

        public bool Update(double now, float level, float threshold)
        {
            if (level >= threshold - (now < openUntil ? Slack : 0f)) openUntil = now + Hold;
            Open = now < openUntil;
            return Open;
        }

        public void Reset()
        {
            openUntil = double.NegativeInfinity;
            Open = false;
        }
    }

    // R1193 (the team's evening with it, 12-26: quiet microphones, talk and words that came only now and then): microphones lie
    // 40 dB apart, and what comes out of a quiet one loses most of its syllables on the way into a piece's voice, its words
    // break off, and friends hardly hear it. This learns how loud somebody's voice usually comes out of theirs, and says what
    // brings it to the loudness everybody has.
    public sealed class MicLevel
    {
        // In dB, the loudness of a talk's strong vowels; how far a voice is brought up or down at most.
        public const double Target = -17.5, Most = 30, Least = -12;
        // The hiss between the words is not brought up above this: it would open the voice-activated gate (VoiceGate).
        const double Hush = -47;
        // Talk is weighed in pieces of so many voiced readings (10 ms), each by its louder ones: the soft ends of words, and
        // what hums between them, say little of how loud somebody is. The last few pieces count, and of these the one a little
        // below the middle: two seconds of screaming leave it where it is, another microphone is known after some ten seconds
        // of talk. Of somebody quite new a tenth of a second is enough to go by.
        const int Piece = 60, Strong = 80, Pieces = 9, Few = 10;
        // The hiss is the quietest of the last three times so many readings without a voice.
        const int Still = 50;
        // How fast the gain moves, in dB a reading.
        const double Slowly = .2;

        readonly double[] piece = new double[Piece], strong = new double[Pieces], sorted = new double[Pieces];
        readonly double[] lows = { -90, -90, -90 };
        PieceEar ear;
        int rate, count, kept, next, many, still, block;
        double power, low, up;

        // How loud this voice usually is, in dB; what to bring it up or down by, as a factor.
        public double Usual { get; private set; } = Target;
        public bool Known => kept > 0;
        public float Gain { get; private set; } = 1f;

        // What was learned of this microphone the last time.
        public void Recall(double usual)
        {
            if (double.IsNaN(usual) || usual < -90 || usual > 0) return;
            for (kept = 0; kept < Pieces / 2; kept++) strong[kept] = usual;
            next = kept;
            Usual = usual;
            up = Wanted();
            Gain = Factor(up);
        }

        // A piece of the microphone's sound (16-bit). `learn`: it is this person who talks.
        public void Hear(byte[] pcm16, int bytes, int sampleRate, bool learn)
        {
            int n = pcm16 == null ? 0 : Math.Min(bytes, pcm16.Length) / 2;
            if (n <= 0 || sampleRate <= 0) return;
            if (ear == null || sampleRate != rate) { ear = new PieceEar(sampleRate, .0003); rate = sampleRate; }
            for (int i = 0; i < n; i++)
            {
                double x = (short)(pcm16[2 * i] | pcm16[2 * i + 1] << 8) / 32768.0;
                power += x * x;
                many++;
                if (!ear.Feed(x)) continue;
                if (!ear.Voiced) Quiet(Decibels(Math.Sqrt(power / many)));
                else if (learn) Weigh(Decibels(ear.Level));
                power = many = 0;
                double to = Wanted() - up;
                up += Known ? Math.Max(-Slowly, Math.Min(Slowly, to)) : to;
            }
            Gain = Factor(up);
        }

        void Weigh(double level)
        {
            int at = count++;
            for (; at > 0 && piece[at - 1] > level; at--) piece[at] = piece[at - 1];
            piece[at] = level;
            if (!Known && count >= Few) Usual = piece[count * Strong / 100];
            if (count < Piece) return;
            strong[next] = piece[Piece * Strong / 100];
            next = (next + 1) % Pieces;
            kept = Math.Min(kept + 1, Pieces);
            count = 0;
            Array.Copy(strong, sorted, kept);
            Array.Sort(sorted, 0, kept);
            Usual = sorted[(kept - 1) * 2 / 5];
        }

        void Quiet(double level)
        {
            low = still == 0 ? level : Math.Min(low, level);
            if (++still < Still) return;
            still = 0;
            // The first time it is all there is to go by.
            if (lows[0] == -90 && lows[1] == -90 && lows[2] == -90) lows[0] = lows[1] = lows[2] = low;
            lows[block] = low;
            block = (block + 1) % lows.Length;
        }

        double Wanted() => Math.Min(Math.Max(Least, Math.Min(Most, Target - Usual)), Math.Max(0, Hush - Math.Min(lows[0], Math.Min(lows[1], lows[2]))));
        static double Decibels(double level) => 20 * Math.Log10(level + 1e-5);
        static float Factor(double db) => (float)Math.Pow(10, db / 20);
    }

    // R1168: the last moment of sound before the voice was loud enough (voice activated): a word that starts softly (ㅅ, ㅎ)
    // is sent from its start. Steam's compressed pieces as they came, each in a buffer that is used again.
    public sealed class VoiceLead
    {
        // How much is sent of it, and how long ago the last of it may have been, in seconds.
        public const double Length = .15, Fresh = .3;
        const int Slots = 16;
        readonly byte[][] pieces = new byte[Slots][];
        readonly int[] lengths = new int[Slots];
        readonly double[] seconds = new double[Slots], times = new double[Slots];
        int first, count;

        public int Count => count;

        public void Keep(byte[] piece, int length, double sound, double now)
        {
            if (piece == null || length <= 0 || length > piece.Length) return;
            if (count == Slots) { first = (first + 1) % Slots; count--; }
            int at = (first + count++) % Slots;
            if (pieces[at] == null || pieces[at].Length < length) pieces[at] = new byte[Math.Max(length, 512)];
            Array.Copy(piece, pieces[at], length);
            lengths[at] = length;
            seconds[at] = sound;
            times[at] = now;
        }

        // Drops all but the last Length seconds (one piece at least); nothing is left when the last one is not Fresh.
        public void Trim(double now)
        {
            if (count > 0 && now - times[(first + count - 1) % Slots] > Fresh) count = 0;
            int keep = 0;
            for (double sound = 0; keep < count && sound < Length - 1e-6; keep++) sound += seconds[(first + count - 1 - keep) % Slots];
            first = (first + count - keep) % Slots;
            count = keep;
        }

        // The oldest one out; its buffer is good until the next Keep.
        public bool Take(out byte[] piece, out int length)
        {
            piece = null;
            length = 0;
            if (count == 0) return false;
            piece = pieces[first];
            length = lengths[first];
            first = (first + 1) % Slots;
            count--;
            return true;
        }

        public void Clear() => count = 0;
    }

    // R1168: the talk key (push to talk). `free`: the keys are the game's now, no text field's and no window's. A key that is
    // already down when they come back was meant for the other - the last letter of a chat line, let go a moment after
    // Enter - and is no talk key until it has been let go: else every such line opened the microphone for half a second.
    public sealed class VoiceKey
    {
        bool stale;

        public bool Talking(bool down, bool free)
        {
            if (!free) { stale = down; return false; }
            if (!down) stale = false;
            return down && !stale;
        }
    }

    // The people I muted, by Steam ID. Kept on this PC only (nobody is told), as "id,id,...".
    public sealed class VoiceMuteList
    {
        public const int Capacity = 500;
        readonly HashSet<ulong> ids = new HashSet<ulong>();

        public int Count => ids.Count;
        public bool Contains(ulong id) => ids.Contains(id);

        // True when it changed.
        public bool Set(ulong id, bool muted)
        {
            if (id == 0) return false;
            if (!muted) return ids.Remove(id);
            if (ids.Count >= Capacity && !ids.Contains(id)) return false;
            return ids.Add(id);
        }

        public string Format() => string.Join(",", ids.OrderBy(x => x).Select(x => x.ToString(CultureInfo.InvariantCulture)));

        public static VoiceMuteList Parse(string text)
        {
            var list = new VoiceMuteList();
            if (string.IsNullOrEmpty(text)) return list;
            foreach (var part in text.Split(','))
                if (ulong.TryParse(part.Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out ulong id)) list.Set(id, true);
            return list;
        }
    }

    // One speaker's sound between the network and the audio thread: 16-bit PCM in on the main thread,
    // floats out on the audio thread at the output's rate (linear interpolation when the two differ).
    //
    // R1168 (user 12-24: "마이크도 확인해줘"). Playback starts a moment (the margin) after the first sound arrives, however
    // much came with it: Steam does not say how long its pieces are, and counted in sound, 60 ms were reached by one long
    // piece with nothing left for the next one's delay (a break every few seconds), while a word shorter than that never
    // began - it came out in front of the next word. The margin grows when sound comes too late for it, and shrinks
    // again while none does. Nearly run dry, the sound is played a little slower until there is more; what is never needed
    // any more (after a stall) a little faster, so nobody stays a third of a second behind; past the most it may hold
    // (maxSeconds) the oldest is cut. Every start, end and cut is faded: no clicks.
    public sealed class VoiceStream
    {
        // The margin at the start, and the most it grows to, in seconds.
        public const double Margin = .06, MaxMargin = .24;
        // A break longer than this is no late piece any more: the talk paused, or everything stood still.
        const double Late = .5;
        // The margin given back in a second of playing without a late piece.
        const double Settle = .004;
        const double Fade = .004;
        // How much faster sound nobody needs any more is played off: a little of it, and a lot.
        const double Hurry = .04, BigHurry = .08, Big = .1;
        // Less than this left at the lowest is too close to running dry: played that much slower until it is made up.
        const double Close = .012;
        // R1193: past this a sample is bent towards full instead of cut off there. Voices are brought to one loudness now
        // (MicLevel), and a scream into a quiet microphone goes far over it.
        const float Knee = .7f;

        readonly object gate = new object();
        readonly float[] ring;
        readonly int cap, fade;
        int read, count, low, spare;
        bool playing;
        double fraction, margin, waited, dryFor, watched, hurried;
        double piece;   // how long the pieces usually are, in samples
        float level;    // the fade, 0..1
        int rise;       // samples still to come that fade in (after a lost piece)
        float louder = -1f;   // the gain of the piece before; the next one's comes in over `fade`: no click

        public int SampleRate { get; }
        public double LastWrite { get; private set; } = double.NegativeInfinity;

        public VoiceStream(int sampleRate, double maxSeconds = .4)
        {
            SampleRate = Math.Max(8000, sampleRate);
            ring = new float[SampleRate];   // one second
            fade = Math.Max(2, (int)(SampleRate * Fade));
            cap = Math.Max(4 * fade, Math.Min(ring.Length, (int)(SampleRate * maxSeconds)));
            margin = Margin;
            dryFor = double.PositiveInfinity;
        }

        public int Buffered { get { lock (gate) return count; } }
        public bool Playing { get { lock (gate) return playing; } }
        public double MarginNow { get { lock (gate) return margin; } }

        public void Write(byte[] pcm16, int bytes, float gain, double now)
        {
            if (pcm16 == null) return;
            int n = Math.Min(bytes, pcm16.Length) / 2;
            if (n <= 0) return;
            if (float.IsNaN(gain) || gain < 0) gain = 0;
            lock (gate)
            {
                LastWrite = now;
                if (!playing && count == 0) waited = 0;
                piece = piece <= 0 ? n : piece + (n - piece) * .1;
                // Longer than all there is room for: its end.
                int from = Math.Max(0, n - cap);
                if (count + n - from > cap) Cut(count + n - from - cap);
                float was = louder < 0 ? gain : louder;
                louder = gain;
                for (int i = from; i < n; i++)
                {
                    float g = i - from < fade ? was + (gain - was) * (i - from + 1) / fade : gain;
                    float s = Bent((short)(pcm16[2 * i] | pcm16[2 * i + 1] << 8) / 32768f * g);
                    if (rise > 0) s *= 1f - (float)rise-- / fade;
                    Append(s);
                }
            }
        }

        // `bytes` of sound were lost on the way (Voice packets are numbered). While the talk is being played its place is
        // kept - the last sound run backwards and faded away, no edge at either end - so the talk after it is not early and
        // the margin is not used up.
        public void Missing(int bytes)
        {
            lock (gate)
            {
                int n = Math.Min(bytes / 2, cap - count), known = Math.Min(count, ring.Length / 2);
                if (!playing || n <= 0 || known < 2) return;
                int end = read + count, turn = Math.Min(Math.Min(n, known - 1), SampleRate / 50);
                for (int i = 0; i < n; i++) Append(i < turn ? ring[(end - 2 - i + ring.Length) % ring.Length] * (1f - (i + 1f) / turn) : 0f);
                rise = fade;
            }
        }

        static float Bent(float s)
        {
            float over = Math.Abs(s) - Knee;
            if (over <= 0) return s;
            over = Knee + (1 - Knee) * (float)Math.Tanh(over / (1 - Knee));
            return s < 0 ? -over : over;
        }

        void Append(float s)
        {
            ring[(read + count) % ring.Length] = s;
            count++;
        }

        // The oldest `n` samples go (20 ms at least, not a sliver with every piece), the sound before and after faded into
        // each other.
        void Cut(int n)
        {
            n = Math.Min(Math.Max(n, SampleRate / 50), count);
            int soft = playing ? Math.Min(fade, count - n) : 0;
            for (int i = 0; i < soft; i++)
            {
                int to = (read + n + i) % ring.Length;
                float w = (i + 1f) / (soft + 1f);
                ring[to] = ring[(read + i) % ring.Length] * (1f - w) + ring[to] * w;
            }
            read = (read + n) % ring.Length;
            count -= n;
            spare = 0;
            low = Math.Min(low, count);
        }

        // Fills `frames` frames of `channels` interleaved samples; `step` is the stream's rate over the
        // output's. Returns how many frames carried sound (the rest are silence).
        public int Read(float[] data, int frames, int channels, double step, float volume)
        {
            if (data == null || channels <= 0) return 0;
            frames = Math.Min(frames, data.Length / channels);
            if (!(step > 0)) step = 1;
            int sounded = 0;
            lock (gate)
            {
                double second = SampleRate / step;   // output frames in a second
                float soft = (float)(step / fade);
                for (int f = 0; f < frames; f++)
                {
                    float s = 0f;
                    if (!playing)
                    {
                        if (count == 0) dryFor += 1 / second;
                        // Or at once, with the margin in hand and a piece more (what a stall held back comes together).
                        else if ((waited += 1 / second) >= (dryFor < Late ? Margin : margin) || count >= margin * SampleRate + piece)
                        {
                            // It ran dry and as much sound as the break was long came at once: that was late, not a pause.
                            if (dryFor < Late && count >= (waited + dryFor * .7) * SampleRate) margin = Math.Min(MaxMargin, margin + dryFor + .02);
                            playing = true;
                            level = 0f;
                            fraction = watched = 0;
                            low = count;
                            spare = 0;
                        }
                    }
                    if (playing)
                    {
                        if (count < 2) { playing = false; count = 0; fraction = dryFor = 0; }
                        else
                        {
                            float a = ring[read], b = ring[(read + 1) % ring.Length];
                            // Down to nothing with the last of the sound, up again when there is more.
                            level = Math.Max(0f, Math.Min(1f, level + (count > fade ? soft : -soft)));
                            s = (float)(a + (b - a) * fraction) * volume * level;
                            double extra = spare == 0 ? 0 : step * (spare < 0 ? -Hurry : spare > Big * SampleRate ? BigHurry : Hurry);
                            fraction += step + extra;
                            hurried += extra;
                            while (fraction >= 1 && count >= 2) { fraction -= 1; read = (read + 1) % ring.Length; count--; }
                            if (hurried >= 1) { hurried -= 1; spare--; }
                            else if (hurried <= -1) { hurried += 1; spare++; }
                            sounded++;
                        }
                    }
                    for (int c = 0; c < channels; c++) data[f * channels + c] = s;
                }
                if (playing) Settled(frames / second);
            }
            return sounded;
        }

        // Once a second: what was never touched in it, past the margin, is sound nobody needs to wait for.
        void Settled(double seconds)
        {
            low = Math.Min(low, count);
            int close = (int)(Close * SampleRate);
            if (low > 2 * close) margin = Math.Max(Margin, margin - Settle * seconds);
            // Too little: at once (not at the end of a talk, when nothing more comes: it is the same sound, drawn out by 4 %).
            if (low < close && spare >= 0) { spare = low - close; low = count; watched = 0; return; }
            if ((watched += seconds) < 1) return;
            watched = 0;
            spare = Math.Max(0, low - (int)(margin * SampleRate));
            low = count;
        }

        public void Clear()
        {
            lock (gate)
            {
                read = count = spare = rise = 0;
                playing = false;
                fraction = waited = hurried = 0;
                dryFor = double.PositiveInfinity;
            }
        }
    }

    // R1193: the same as VoiceStream for the readings of a voice: in on the main thread as they come, out on the audio thread
    // one every 10 ms. The same rules: a moment's margin at the start, more of it when readings come too late, less again while
    // none do. Readings cannot be played slower or faster: nearly run dry, one in ten is said twice; of what nobody needs any
    // more the quiet ones are left out, or one in ten when there is no quiet moment, never the start of a syllable.
    public sealed class TalkStream
    {
        // In readings (10 ms).
        const double Margin = 6, MaxMargin = 24, Settle = .4;
        const int Most = 40, Late = 50, Close = 2, Window = 100, Often = 10;

        readonly object gate = new object();
        readonly TalkReading[] ring = new TalkReading[Most + 1];
        int read, count, low, waited, dry = Late, watched, spare, kept;
        double margin = Margin, piece;
        bool playing;
        TalkReading last;

        public double LastWrite { get; private set; } = double.NegativeInfinity;
        public int Buffered { get { lock (gate) return count; } }
        public double MarginNow { get { lock (gate) return margin; } }

        public void Write(TalkReading[] talk, int n, double now)
        {
            n = Math.Min(n, talk?.Length ?? 0);
            if (n <= 0) return;
            lock (gate)
            {
                LastWrite = now;
                if (!playing && count == 0) waited = 0;
                piece = piece <= 0 ? n : piece + (n - piece) * .1;
                for (int i = Math.Max(0, n - Most); i < n; i++) Append(talk[i]);
            }
        }

        // `n` readings were lost on the way: their place is kept, the last one fading away in it.
        public void Missing(int n)
        {
            lock (gate)
            {
                if (!playing || count == 0) return;
                var fading = ring[(read + count - 1) % ring.Length];
                for (n = Math.Min(n, Most - count); n > 0; n--) Append(fading = fading.Fading());
            }
        }

        void Append(TalkReading talk)
        {
            ring[(read + count) % ring.Length] = talk;
            if (++count > Most) Take();
        }

        TalkReading Take()
        {
            var talk = ring[read];
            read = (read + 1) % ring.Length;
            low = Math.Min(low, --count);
            return talk;
        }

        // What is said in the next 10 ms; false when nothing is. Where the readings stop (the end, or the next are late) the
        // last one fades away.
        public bool Next(out TalkReading talk)
        {
            lock (gate)
            {
                if (playing && count == 0) { playing = false; dry = 0; }
                if (!playing && !Start())
                {
                    talk = last = last.Fading();
                    return talk.Level > 0;
                }
                if (++watched >= Window || (low < Close && spare >= 0))
                {
                    // What lay there untouched for a second, past the margin, is not needed; next to nothing is too little at once.
                    spare = low < Close ? low - Close : Math.Max(0, (int)(low - margin));
                    if (watched >= Window) margin = Math.Max(Margin, margin - Settle);
                    low = count;
                    watched = 0;
                }
                kept++;
                if (spare < 0 && kept > Often) { spare++; kept = 0; talk = last = last.Again(); return true; }
                for (; spare > 0 && count > 1 && !ring[read].Onset && (kept > Often || ring[read].Level <= 0); spare--) { Take(); kept = 0; }
                talk = last = Take();
                return true;
            }
        }

        bool Start()
        {
            if (count == 0) { if (dry < Late) dry++; return false; }
            // Or at once, with the margin in hand and a piece more (what a stall held back comes together).
            if (++waited < (dry < Late ? Margin : margin) && count < margin + piece) return false;
            // It ran dry and as much as the break was long came at once: that was late, not a pause.
            if (dry < Late && count >= waited + dry * .7) margin = Math.Min(MaxMargin, margin + dry + 2);
            low = count;
            watched = spare = 0;
            return playing = true;
        }
    }
}
