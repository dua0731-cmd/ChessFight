using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using Steamworks;
using UnityEngine;

namespace ChessFight.Network
{
    // Voice chat over Steam (Docs/Architecture/UI.md "음성 채팅", R131). ISteamUser records the microphone
    // and compresses it, SteamNetworkingMessages carries each piece to everyone in the channel my voice
    // goes to (unreliable, VoiceWire.SteamChannel), and ISteamUser decompresses what arrives; the game
    // plays it (VoicePlayback) and draws who is talking (VoiceBoard).
    //
    // Two channels (Core/Voice.cs): the party everywhere, the team in a match room. My voice goes to the
    // match sheet's pick, else to the party while someone else is in it, else to the team. Sound that
    // arrives is played only from someone really in that channel with me, whatever a packet claims.
    // Muted people are dropped before decoding and never show as talking.
    //
    // R1193 (user 12-26: "일단 이 게임의 전체 음성 채팅이 되도록 해야 하고, 이 기능도 설정에서 변경할 수 있게 해야 해"): and
    // everybody else in the match, on the channel All. They hear a piece's voice (PieceVoice.cs) and see the words in a
    // bubble (BubbleWire). For this trial the sound that goes to them is the same as the team's and it is the listener's PC
    // that turns it into the piece's voice, so that each player can choose the voice; for a release the speaker's PC has to
    // do it, or a changed game could play the real voice.
    public sealed class SteamVoice : IDisposable
    {
        // How long after the last piece of sound someone still shows as talking, in seconds.
        public const float TalkingFor = .3f;
        // Push to talk: Steam keeps recording a moment after the key is let go; that tail still goes out.
        const float ReleaseTail = .4f;
        // Someone silent this long starts a fresh sequence (they may have restarted the game).
        const float SequenceReset = 2f;
        const int MostLost = 10;

        readonly SteamSession session;
        readonly Callback<SteamNetworkingMessagesSessionRequest_t> requests;
        readonly IntPtr[] incoming = new IntPtr[32];
        byte[] captured = new byte[VoiceWire.MaxPayload];
        readonly byte[] arrived = new byte[VoiceWire.HeaderBytes + VoiceWire.MaxPayload];
        readonly byte[] compressed = new byte[VoiceWire.MaxPayload];
        byte[] pcm = new byte[48000];
        // One packet's bytes, used again and again; pinned for as long as this lives.
        readonly byte[] outgoing = new byte[VoiceWire.HeaderBytes + VoiceWire.MaxPayload];
        GCHandle outgoingPin;
        readonly VoiceGate gate = new VoiceGate();
        readonly VoiceLead lead = new VoiceLead();
        readonly Dictionary<ulong, ushort> sequences = new Dictionary<ulong, ushort>();
        readonly Dictionary<ulong, float> heardAt = new Dictionary<ulong, float>();
        readonly Dictionary<ulong, VoiceChannel> heardOn = new Dictionary<ulong, VoiceChannel>();
        readonly HashSet<ulong> party = new HashSet<ulong>();
        readonly List<ulong> recipients = new List<ulong>();
        // R1193: every other person in this match (its spectators too) or in this practice yard.
        readonly HashSet<ulong> around = new HashSet<ulong>();
        float nextAround;
        ulong aroundOf;
        readonly List<ulong> stale = new List<ulong>();
        bool recording, held, disposed;
        ushort sequence;
        float sentAt = -10f, releasedAt = -10f, level, nextPrune;
        VoiceChannel sentOn = VoiceChannel.Team;

        // ---------- what the runtime sets every frame ----------
        public bool Enabled = true;                           // 설정 → 음성 채팅
        public bool ListenParty = true, ListenTeam = true;    // 파티·팀 음성 자동 참여
        public bool PushToTalk = true;                        // 누르고 말하기; false: 자동으로 켜지기
        public bool TalkHeld;                                 // the talk key is down
        public float Threshold = .3f;                         // 켜지는 크기 (VoiceLevel scale)
        public int GainPercent = 100;                         // 마이크 크기
        public VoiceChannel? Picked;                          // the match sheet's pick; null: the default
        public bool Testing;                                  // the settings page is open: record and meter
        public bool Echo;                                     // ... and play my own voice back
        public int SampleRate = 48000;                        // what the playback wants (11025-48000)
        public bool AllOn = true;                             // 전체 음성 채팅 (R1193)
        public bool Stage;                                    // pieces stand in a match or in the yard: All is for there only
        public bool MatesAsPieces;                            // 우리 편도 기물 목소리로
        public bool EchoPiece = true;                         // the settings page plays my own voice as a piece's
        public Func<ulong, bool> Muted;
        // Decoded sound for the speakers: who (Self for the echo), 16-bit PCM, its length in bytes, gain.
        public Action<ulong, byte[], int, float> Sink;
        // R1168: sound lost on the way, told before the next piece of that speaker's: who, about how many bytes of PCM.
        public Action<ulong, int> Missed;
        // R1193: the same two for sound that is to come out as a piece's voice: 16-bit PCM at PieceVoices.Rate.
        public Action<ulong, byte[], int, float> PieceSink;
        public Action<ulong, int> PieceMissed;
        // My own voice as it is recorded, for the words (SpeechToText): PCM at SampleRate, bytes, gain, whether it goes out.
        public Action<byte[], int, float, bool> Mine;
        // Somebody's words for the bubble over their piece: who, which utterance, the last of it, shouted, the words.
        public Action<ulong, ushort, bool, bool, string> Said;

        // ---------- what it says back ----------
        public VoiceChannel? Target { get; private set; }
        public bool PartyUsable { get; private set; }
        public bool TeamUsable { get; private set; }
        public int PartyOthers { get; private set; }
        public int TeamOthers { get; private set; }
        // Everybody around can be heard, and (with a seat, not from a spectator's) spoken to.
        public bool AllUsable { get; private set; }
        bool AllSpeak => AllUsable && (session.Match == 0 || session.YardScene || session.Roster.ContainsKey(session.Self));
        public float MicLevel => level;
        public bool Recording => recording;
        public bool Sending => Time.realtimeSinceStartup - sentAt < TalkingFor;
        // Why the microphone gives nothing, for the settings page; "" when all is well.
        public string Problem { get; private set; } = "";

        public SteamVoice(SteamSession session)
        {
            this.session = session;
            outgoingPin = GCHandle.Alloc(outgoing, GCHandleType.Pinned);
            requests = Callback<SteamNetworkingMessagesSessionRequest_t>.Create(c =>
            {
                if (disposed || !Enabled) return;
                ulong id = c.m_identityRemote.GetSteamID64();
                // Party voice comes from outside any match, where the movement layer accepts nobody.
                if (session.IsPeer(id) || Array.IndexOf(session.PartyMembers, id) >= 0 || session.IsYardPeer(id))
                    SteamPeer.Accept(session, ref c.m_identityRemote);
            });
        }

        int MyTeam => session.Match != 0 && session.Roster.TryGetValue(session.Self, out var me) ? me.Team : -1;

        public void Tick()
        {
            if (disposed || !session.Online) return;
            float now = Time.realtimeSinceStartup;
            session.VoiceOn = Enabled;
            Refresh();
            if (held && !TalkHeld) releasedAt = now;
            held = TalkHeld;
            Capture(now);
            Receive(now);
            if (now >= nextPrune) Prune(now);
        }

        // Who is in my channels right now, and where my voice goes.
        void Refresh()
        {
            session.PartyInto(party);
            party.Remove(session.Self);
            party.RemoveWhere(IsBot);
            PartyOthers = party.Count;
            int team = MyTeam;
            TeamOthers = 0;
            if (team >= 0)
                foreach (var p in session.Roster.Values)
                    if (p.Id != session.Self && p.Team == team && !BotIdentity.IsBot(p.Id)) TeamOthers++;
            PartyUsable = Enabled && ListenParty && PartyOthers > 0;
            TeamUsable = Enabled && ListenTeam && team >= 0;
            Target = Enabled ? VoiceRules.Resolve(Picked, PartyUsable, TeamUsable, PartyOthers > 0) : null;
            RefreshAround();
            AllUsable = Enabled && AllOn && Stage;
        }

        void RefreshAround()
        {
            float now = Time.realtimeSinceStartup;
            ulong place = !Stage ? 0 : session.YardScene ? session.Yard : session.Match;
            if (place == aroundOf && now < nextAround) return;
            aroundOf = place;
            nextAround = now + .5f;
            around.Clear();
            if (place == 0) return;
            if (session.YardScene) foreach (ulong id in session.YardMembers()) around.Add(id);
            else
            {
                foreach (ulong id in session.Roster.Keys) around.Add(id);
                foreach (ulong id in session.Spectators) around.Add(id);
            }
            around.Remove(session.Self);
            around.RemoveWhere(IsBot);
        }

        static readonly Predicate<ulong> IsBot = BotIdentity.IsBot;

        // ---------- my microphone ----------

        void Capture(float now)
        {
            bool want = Enabled && (Testing || ((Target != null || AllSpeak) && (!PushToTalk || TalkHeld)));
            if (want && !recording)
            {
                SteamUser.StartVoiceRecording();
                recording = true;
                gate.Reset();
                lead.Clear();
            }
            else if (!want && recording)
            {
                SteamUser.StopVoiceRecording();
                recording = false;
            }
            bool got = false;
            // Read even after stopping: the tail Steam keeps comes out here, and reading empties it.
            for (int round = 0; round < 8; round++)
            {
                var available = SteamUser.GetAvailableVoice(out uint size);
                if (available == EVoiceResult.k_EVoiceResultRestricted) { Problem = Loc.T("Steam이 이 계정의 음성을 막았어요."); break; }
                if (available != EVoiceResult.k_EVoiceResultOK || size == 0) break;
                // R1168: after a stall (a scene loading with the microphone open) more waits than one packet takes. GetVoice
                // then gives nothing and takes nothing out, so it had to be read with more room, or no word went out any more.
                if (size > captured.Length && size < 1 << 22) captured = new byte[size + VoiceWire.MaxPayload];
                var result = SteamUser.GetVoice(true, captured, (uint)captured.Length, out uint written);
                if (result != EVoiceResult.k_EVoiceResultOK || written == 0 || written > captured.Length) break;
                got = true;
                Problem = "";
                Spoken(captured, (int)written, now);
            }
            if (!got) level = Mathf.MoveTowards(level, 0f, Time.unscaledDeltaTime * 1.5f);
        }

        // One piece of my voice: measured (the meter and the voice-activated mode), sent if it should be,
        // played back to me on the settings page if asked.
        void Spoken(byte[] voice, int length, float now)
        {
            float gain = GainPercent / 100f;
            int bytes = Decode(voice, length, SampleRate);
            float piece = VoiceLevel.FromRms(VoiceLevel.Rms(pcm, bytes) * gain);
            level = piece > level ? piece : Mathf.Lerp(level, piece, .35f);
            // Push to talk: while the key is down and for Steam's tail after it. On the settings page the
            // microphone runs for the meter without the key, and that sound stays here.
            bool talking = PushToTalk ? TalkHeld || now - releasedAt < ReleaseTail : gate.Update(now, piece, Threshold);
            bool open = Target != null || AllSpeak;
            if (!open || PushToTalk) lead.Clear();
            if (talking && open)
            {
                // What came just before it was loud enough goes first: the soft start of the word.
                lead.Trim(now);
                while (lead.Take(out var early, out int earlyLength)) Send(early, earlyLength, now);
                Send(voice, length, now);
            }
            else if (open && !PushToTalk && length <= VoiceWire.MaxPayload)
                lead.Keep(voice, length, bytes / 2.0 / Mathf.Clamp(SampleRate, 11025, 48000), now);
            if (open && bytes > 0) Mine?.Invoke(pcm, bytes, gain, talking);
            if (!Testing || !Echo || bytes <= 0) return;
            if (!EchoPiece) Sink?.Invoke(session.Self, pcm, bytes, gain);
            else if ((bytes = Decode(voice, length, PieceVoices.Rate)) > 0) PieceSink?.Invoke(session.Self, pcm, bytes, gain);
        }

        // My real voice goes to the channel it is meant for; everybody else around gets it as All, under the same number.
        void Send(byte[] voice, int length, float now)
        {
            // More than a packet holds is the sound of a long stall: too old to be worth saying.
            if (length > VoiceWire.MaxPayload) return;
            Mates();
            sentAt = now;
            sentOn = Target ?? VoiceChannel.All;
            sequence++;
            if (recipients.Count > 0)
            {
                int bytes = VoiceWire.Encode(outgoing, sentOn, GainPercent, sequence, voice, length);
                foreach (ulong id in recipients)
                    SteamPeer.Send(session, id, outgoingPin.AddrOfPinnedObject(), bytes, SteamSend.Unreliable, VoiceWire.SteamChannel);
            }
            if (!AllSpeak || around.Count == 0) return;
            int size = VoiceWire.Encode(outgoing, VoiceChannel.All, GainPercent, sequence, voice, length);
            foreach (ulong id in around)
                if (!recipients.Contains(id))
                    SteamPeer.Send(session, id, outgoingPin.AddrOfPinnedObject(), size, SteamSend.Unreliable, VoiceWire.SteamChannel);
        }

        // Who gets my real voice: my channel's people. While All is on, somebody of my party on the other team is an opponent
        // like any other and hears the piece.
        void Mates()
        {
            recipients.Clear();
            if (Target == null) return;
            int team = MyTeam;
            if (Target == VoiceChannel.Party)
            {
                foreach (ulong id in party)
                    if (!(AllSpeak && team >= 0 && session.Roster.TryGetValue(id, out var p) && p.Team != team)) recipients.Add(id);
            }
            else
                foreach (var p in session.Roster.Values)
                    if (p.Team == team && p.Id != session.Self && !BotIdentity.IsBot(p.Id)) recipients.Add(p.Id);
        }

        // My words (swears covered) to everyone who hears me here.
        public void Say(ushort number, bool last, bool shout, string text)
        {
            if (disposed || !Enabled || !Stage || !session.Online || around.Count == 0) return;
            Mates();
            int bytes = BubbleWire.Encode(outgoing, number, last, shout, text);
            foreach (ulong id in around)
                if (AllSpeak || recipients.Contains(id))
                    SteamPeer.Send(session, id, outgoingPin.AddrOfPinnedObject(), bytes, SteamSend.Reliable, VoiceWire.SteamChannel);
        }

        // ---------- what arrives ----------

        void Receive(float now)
        {
            for (int round = 0; round < 8; round++)
            {
                int count = SteamNetworkingMessages.ReceiveMessagesOnChannel(VoiceWire.SteamChannel, incoming, incoming.Length);
                for (int i = 0; i < count; i++)
                {
                    try
                    {
                        var message = SteamNetworkingMessage_t.FromIntPtr(incoming[i]);
                        ulong sender = message.m_identityPeer.GetSteamID64();
                        int size = message.m_cbSize;
                        // Off means off: what arrives is only emptied out.
                        if (!Enabled || sender == session.Self || BotIdentity.IsBot(sender) || size <= VoiceWire.HeaderBytes || size > arrived.Length) continue;
                        Marshal.Copy(message.m_pData, arrived, 0, size);
                        if (BubbleWire.TryDecode(arrived, size, out ushort number, out bool last, out bool shout, out string words))
                        {
                            if (Stage && around.Contains(sender) && (Muted == null || !Muted(sender))) Said?.Invoke(sender, number, last, shout, words);
                            continue;
                        }
                        if (!VoiceWire.TryDecode(arrived, size, out var channel, out int gain, out ushort seq, out int offset, out int length)) continue;
                        if (!Hears(sender, channel)) continue;
                        if (Muted != null && Muted(sender)) continue;
                        int lost = 0;
                        if (sequences.TryGetValue(sender, out ushort before) && heardAt.TryGetValue(sender, out float lastAt))
                        {
                            if (now - lastAt < SequenceReset && !VoiceWire.Newer(seq, before)) continue;
                            if (now - lastAt < TalkingFor) lost = (ushort)(seq - before) - 1;
                        }
                        sequences[sender] = seq;
                        heardAt[sender] = now;
                        heardOn[sender] = channel;
                        Buffer.BlockCopy(arrived, offset, compressed, 0, length);
                        bool piece = channel == VoiceChannel.All || (MatesAsPieces && Stage && around.Contains(sender));
                        int rate = piece ? PieceVoices.Rate : SampleRate;
                        int bytes = Decode(compressed, length, rate);
                        if (bytes <= 0) continue;
                        // A few packets short in the middle of a talk (many: it was going to someone else meanwhile), each
                        // taken for as long as this one: the listener keeps their place.
                        if (lost > 0 && lost <= MostLost)
                            (piece ? PieceMissed : Missed)?.Invoke(sender, (int)Math.Min((long)lost * Math.Min(bytes, rate / 5), rate * 2L / 5));
                        (piece ? PieceSink : Sink)?.Invoke(sender, pcm, bytes, gain / 100f);
                    }
                    catch (Exception e)
                    {
                        // One message that throws must not cost the others, nor leave them unreleased (R297).
                        ReceiveErrors.Log(VoiceWire.SteamChannel, e);
                    }
                    finally
                    {
                        SteamNetworkingMessage_t.Release(incoming[i]);
                        incoming[i] = IntPtr.Zero;
                    }
                }
                if (count < incoming.Length) break;
            }
        }

        bool Hears(ulong sender, VoiceChannel channel)
        {
            int team = MyTeam;
            bool mate = team >= 0 && session.Roster.TryGetValue(sender, out var p) && p.Team == team;
            return VoiceRules.Hear(channel, party.Contains(sender), mate, ListenParty, ListenTeam,
                                   around.Contains(sender) && (session.YardScene || session.Roster.ContainsKey(sender)), AllUsable);
        }

        // Steam's compressed voice into `pcm` (16-bit mono at `hertz`); its length in bytes, 0 if none.
        int Decode(byte[] voice, int length, int hertz)
        {
            uint rate = (uint)Mathf.Clamp(hertz, 11025, 48000);
            var result = SteamUser.DecompressVoice(voice, (uint)length, pcm, (uint)pcm.Length, out uint written, rate);
            if (result == EVoiceResult.k_EVoiceResultBufferTooSmall && written > pcm.Length && written < 1 << 22)
            {
                pcm = new byte[written];
                result = SteamUser.DecompressVoice(voice, (uint)length, pcm, (uint)pcm.Length, out written, rate);
            }
            return result == EVoiceResult.k_EVoiceResultOK ? (int)Math.Min(written, (uint)pcm.Length) : 0;
        }

        // ---------- who is talking ----------

        public bool IsTalking(ulong id, out VoiceChannel channel)
        {
            channel = VoiceChannel.Team;
            if (id == session.Self)
            {
                channel = sentOn;
                return Sending;
            }
            if (!heardAt.TryGetValue(id, out float at) || Time.realtimeSinceStartup - at > TalkingFor) return false;
            channel = heardOn[id];
            return true;
        }

        // Everyone heard within TalkingFor, me included while my voice goes out.
        public void Talkers(List<(ulong id, VoiceChannel channel)> into)
        {
            into.Clear();
            float now = Time.realtimeSinceStartup;
            if (Sending) into.Add((session.Self, sentOn));
            foreach (var pair in heardAt)
                if (now - pair.Value <= TalkingFor) into.Add((pair.Key, heardOn[pair.Key]));
        }

        void Prune(float now)
        {
            nextPrune = now + 10f;
            stale.Clear();
            foreach (var pair in heardAt) if (now - pair.Value > 30f) stale.Add(pair.Key);
            foreach (ulong id in stale) { heardAt.Remove(id); heardOn.Remove(id); sequences.Remove(id); }
        }

        public void Dispose()
        {
            if (disposed) return;
            disposed = true;
            requests?.Dispose();
            if (outgoingPin.IsAllocated) outgoingPin.Free();
            if (recording && session.Online)
            {
                try { SteamUser.StopVoiceRecording(); } catch (InvalidOperationException) { }
            }
            recording = false;
        }
    }
}
