using System.Collections.Generic;
using ChessFight.Network;
using UnityEngine;

namespace ChessFight.Game
{
    // Plays the voices (Docs/Architecture/UI.md "음성 채팅", R131): one 2D audio source per speaker, fed
    // on the audio thread from a VoiceStream, everyone at the same loudness wherever they stand (the user:
    // no near-only voices), at settings → 소리 → 음성 채팅. Steam-agnostic: the runtime pushes decoded
    // 16-bit PCM in (SteamVoice.Sink).
    //
    // R1193: and the voices that come out as a piece's (PushPiece): readings of a talk instead of its sound, and a PieceVoice
    // that speaks after them, softer from far off and a little to the side they come from, so that one of ten can be found.
    [DisallowMultipleComponent]
    public sealed class VoicePlayback : MonoBehaviour
    {
        // A speaker silent this long gives its source back.
        const float IdleSeconds = 20f;

        sealed class Speaker
        {
            public GameObject Host;
            public VoiceStream Stream;
            public VoiceOutput Output;
        }

        sealed class PieceSpeaker
        {
            public GameObject Host;
            public TalkStream Stream;
            public PieceVoiceOutput Output;
            public PieceVoiceKind Kind;
            public PieceKind Piece;
        }

        readonly Dictionary<ulong, Speaker> speakers = new Dictionary<ulong, Speaker>();
        readonly Dictionary<ulong, PieceSpeaker> pieces = new Dictionary<ulong, PieceSpeaker>();
        readonly Dictionary<PieceKind, SyllableBank> banks = new Dictionary<PieceKind, SyllableBank>();
        readonly List<ulong> idle = new List<ulong>();
        AudioClip silence;
        int outputRate;

        public float Volume { get; set; } = 1f;

        int OutputRate
        {
            get
            {
                if (outputRate <= 0) outputRate = AudioSettings.outputSampleRate > 0 ? AudioSettings.outputSampleRate : 48000;
                return outputRate;
            }
        }

        // The rate decoded voice should come at: the output's own, within what Steam decodes (11025-48000),
        // so most PCs need no resampling at all.
        public int DecodeRate => Mathf.Clamp(OutputRate, 11025, 48000);

        public void Push(ulong id, byte[] pcm, int bytes, float gain)
        {
            if (pcm == null || bytes <= 0) return;
            if (!speakers.TryGetValue(id, out var speaker)) speakers[id] = speaker = Create(id);
            speaker.Stream.Write(pcm, bytes, gain, Time.realtimeSinceStartupAsDouble);
        }

        // R1168: sound of this speaker's was lost on the way (SteamVoice.Missed).
        public void Missing(ulong id, int bytes)
        {
            if (speakers.TryGetValue(id, out var speaker)) speaker.Stream.Missing(bytes);
        }

        // ---------- the pieces' voices (R1193) ----------

        // Which voice the pieces have (설정 → 기물 목소리), how far they are heard (기물 목소리가 들리는 거리), and which piece
        // somebody is now.
        public PieceVoiceKind PieceVoice { get; set; }
        public int Reach { get; set; } = 1;
        public System.Func<ulong, PieceKind> PieceOf { get; set; }

        // Full to so many metres from the camera, down to this share from so many on: near ones only, everybody, all alike.
        static readonly (float near, float far, float softest)[] Reaches = { (5f, 25f, 0f), (7f, 40f, .3f), (7f, 40f, 1f) };
        const float Side = .55f;

        // `count` readings of somebody's talk (SteamVoice.PieceSink).
        public void PushPiece(ulong id, TalkReading[] talk, int count)
        {
            if (talk == null || count <= 0) return;
            if (!pieces.TryGetValue(id, out var speaker))
            {
                var stream = new TalkStream();
                var output = Host<PieceVoiceOutput>("Piece voice " + id, out var host);
                output.Step = (double)PieceVoices.Rate / OutputRate;
                output.Stream = stream;
                pieces[id] = speaker = new PieceSpeaker { Host = host, Stream = stream, Output = output };
            }
            Dress(id, speaker);
            Place(id, speaker);
            speaker.Stream.Write(talk, count, Time.realtimeSinceStartupAsDouble);
        }

        public void PieceMissing(ulong id, int count)
        {
            if (pieces.TryGetValue(id, out var speaker)) speaker.Stream.Missing(count);
        }

        // A new voice when the piece is another one (a promotion) or another voice was chosen.
        void Dress(ulong id, PieceSpeaker speaker)
        {
            var piece = PieceOf != null ? PieceOf(id) : PieceKind.Pawn;
            if (speaker.Output.Voice != null && speaker.Kind == PieceVoice && speaker.Piece == piece) return;
            speaker.Kind = PieceVoice;
            speaker.Piece = piece;
            speaker.Output.Loudness = (float)PieceVoices.Gain(PieceVoice, piece);
            speaker.Output.Voice = PieceVoices.Make(PieceVoice, piece, PieceVoice == PieceVoiceKind.Feel ? Bank(piece) : null, Tone(id));
        }

        // Two pawns are told apart: each player's a little lower or higher, the same on every PC.
        static double Tone(ulong id) => (id * 0x9E3779B97F4A7C15UL >> 40) / (double)(1 << 24) * 2 - 1;

        SyllableBank Bank(PieceKind piece)
        {
            if (banks.TryGetValue(piece, out var bank)) return bank;
            var file = Resources.Load<TextAsset>(PieceVoices.BankName(piece));
            bank = file != null ? SyllableBank.Read(file.bytes) : null;
            if (file != null) Resources.UnloadAsset(file);
            if (bank == null) Debug.LogWarning("[ChessFight] 기물 목소리 소리 파일을 읽지 못함: " + PieceVoices.BankName(piece));
            return banks[piece] = bank;
        }

        // Behind a loading screen, one a call: the sounds of the next kind of piece, which otherwise stop the match for a
        // moment when somebody first speaks as one. False when none is left.
        public bool Warm()
        {
            if (PieceVoice != PieceVoiceKind.Feel) return false;
            for (var piece = PieceKind.Pawn; piece <= PieceKind.Queen; piece++)
                if (!banks.ContainsKey(piece)) { Bank(piece); return true; }
            return false;
        }

        void Place(ulong id, PieceSpeaker speaker)
        {
            float gain = 1f, side = 0f;
            var piece = SpeakingPieces.Of(id);
            var camera = piece != null && !piece.Self ? Camera.main : null;
            if (camera != null)
            {
                Vector3 to = piece.Head - camera.transform.position;
                var (near, far, softest) = Reaches[Mathf.Clamp(Reach, 0, Reaches.Length - 1)];
                gain = Mathf.Lerp(1f, softest, Mathf.InverseLerp(near, far, to.magnitude));
                side = Vector3.Dot(to.normalized, camera.transform.right) * Side;
            }
            speaker.Output.Left = Volume * gain * Mathf.Min(1f, 1f - side);
            speaker.Output.Right = Volume * gain * Mathf.Min(1f, 1f + side);
        }

        void OnEnable() => AudioSettings.OnAudioConfigurationChanged += OutputChanged;
        void OnDisable() => AudioSettings.OnAudioConfigurationChanged -= OutputChanged;

        // R1168: another output device (a headset put in or taken out). Unity stops every source and empties the clips made in
        // code, so whoever was talking went silent until they had said nothing for IdleSeconds. All is made anew, at the new
        // device's rate, with the next piece.
        void OutputChanged(bool deviceWasChanged)
        {
            Clear();
            if (silence != null) Destroy(silence);
            silence = null;
            outputRate = 0;
        }

        Speaker Create(ulong id)
        {
            var stream = new VoiceStream(DecodeRate);
            var output = Host<VoiceOutput>("Voice " + id, out var host);
            output.Stream = stream;
            output.Step = (double)stream.SampleRate / OutputRate;
            output.Volume = Volume;
            return new Speaker { Host = host, Stream = stream, Output = output };
        }

        // A source that plays silence, and the component that writes the voice over it.
        T Host<T>(string name, out GameObject host) where T : MonoBehaviour
        {
            host = new GameObject(name);
            host.transform.SetParent(transform, false);
            var source = host.AddComponent<AudioSource>();
            source.clip = Silence();
            source.loop = true;
            source.playOnAwake = false;
            source.spatialBlend = 0f;
            source.priority = 0;
            source.bypassEffects = source.bypassListenerEffects = source.bypassReverbZones = true;
            var output = host.AddComponent<T>();
            source.Play();
            return output;
        }

        // The source plays this silence; VoiceOutput writes the voice over it.
        AudioClip Silence()
        {
            if (silence == null)
            {
                silence = AudioClip.Create("Voice carrier", 1024, 1, OutputRate, false);
                silence.SetData(new float[1024], 0);
            }
            return silence;
        }

        void Update()
        {
            double now = Time.realtimeSinceStartupAsDouble;
            idle.Clear();
            foreach (var pair in speakers)
            {
                pair.Value.Output.Volume = Volume;
                if (now - pair.Value.Stream.LastWrite > IdleSeconds) idle.Add(pair.Key);
            }
            foreach (ulong id in idle) Forget(id);
            idle.Clear();
            foreach (var pair in pieces)
            {
                Place(pair.Key, pair.Value);
                if (now - pair.Value.Stream.LastWrite > IdleSeconds) idle.Add(pair.Key);
            }
            foreach (ulong id in idle)
            {
                if (pieces[id].Host != null) Destroy(pieces[id].Host);
                pieces.Remove(id);
            }
        }

        void Forget(ulong id)
        {
            if (!speakers.TryGetValue(id, out var speaker)) return;
            speakers.Remove(id);
            if (speaker.Host != null) Destroy(speaker.Host);
        }

        public void Clear()
        {
            foreach (var speaker in speakers.Values) if (speaker.Host != null) Destroy(speaker.Host);
            speakers.Clear();
            foreach (var speaker in pieces.Values) if (speaker.Host != null) Destroy(speaker.Host);
            pieces.Clear();
        }

        void OnDestroy()
        {
            Clear();
            if (silence != null) Destroy(silence);
        }
    }

    // The audio thread's end of one speaker: the source's silence replaced by the stream.
    [DisallowMultipleComponent]
    public sealed class VoiceOutput : MonoBehaviour
    {
        public VoiceStream Stream;
        public double Step = 1;
        public volatile float Volume = 1f;

        void OnAudioFilterRead(float[] data, int channels)
        {
            var stream = Stream;
            if (stream == null || channels <= 0) return;
            stream.Read(data, data.Length / channels, channels, Step, Volume);
        }
    }

    // R1193: the same end for a voice that comes out as a piece's: a reading of the talk every 10 ms into the voice, whose
    // samples come at PieceVoices.Rate and are brought up to the output's rate here. It goes on a moment after the talk for
    // what still rings.
    [DisallowMultipleComponent]
    public sealed class PieceVoiceOutput : MonoBehaviour
    {
        const int RingsFor = 150;   // readings
        public TalkStream Stream;
        public double Step = 1;
        public volatile IPieceVoice Voice;
        public volatile float Loudness = 1f, Left = 1f, Right = 1f;

        double at;
        float a, b, c, d, left, right;
        int next, ringing;

        void OnAudioFilterRead(float[] data, int channels)
        {
            var stream = Stream;
            var voice = Voice;
            if (stream == null || voice == null || channels <= 0) return;
            int frames = data.Length / channels;
            float loud = Loudness, l = Left, r = Right;
            for (int i = 0; i < frames; i++)
            {
                for (at += Step; at >= 1; at -= 1)
                {
                    if (--next < 0)
                    {
                        next = PieceVoices.Hop - 1;
                        if (stream.Next(out var talk)) ringing = RingsFor;
                        else if (ringing > 0) ringing--;
                        if (ringing > 0) voice.Hear(talk);
                    }
                    a = b; b = c; c = d;
                    d = ringing > 0 ? (float)System.Math.Tanh(voice.Step() * loud) : 0f;
                }
                // Between the four last samples (Hermite), and the volume moves smoothly.
                float t = (float)at, m = (c - a) * .5f, n = (d - b) * .5f;
                float y = ((2 * b - 2 * c + m + n) * t + (3 * c - 3 * b - 2 * m - n)) * t * t + m * t + b;
                left += (l - left) * .002f;
                right += (r - right) * .002f;
                int o = i * channels;
                if (channels == 1) { data[o] = y * (left + right) * .5f; continue; }
                data[o] = y * left;
                data[o + 1] = y * right;
                for (int k = 2; k < channels; k++) data[o + k] = 0f;
            }
        }
    }
}
