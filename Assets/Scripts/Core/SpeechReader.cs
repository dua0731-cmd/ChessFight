using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;

namespace ChessFight.Network
{
    // R1193: turns speech into words on this PC, for the bubbles (nothing is sent anywhere). The recogniser is SenseVoiceSmall
    // (FunASR, int8) run by sherpa-onnx 2.0.4 (Apache 2.0). Its four files (Files) lie in StreamingAssets/Speech of a finished
    // build (Tools/Get-SpeechFiles.ps1 fetches them) and are not in the repository (260 MB): without them the bubbles show "…".
    //
    // Loaded by hand from their full path, because Windows has an older onnxruntime.dll of its own that a plain DllImport may
    // find first. All of it belongs to one thread (SpeechToText's).
    public sealed class SpeechReader : IDisposable
    {
        public const string Version = "2.0.4";
        const string Model = "model.int8.onnx", Tokens = "tokens.txt";
        static readonly bool Windows = Environment.OSVersion.Platform == PlatformID.Win32NT;
        static readonly string[] Libraries = Windows ? new[] { "onnxruntime.dll", "sherpa-onnx-c-api.dll" }
                                                     : new[] { "libonnxruntime.so", "libsherpa-onnx-c-api.so" };

        public static bool Present(string folder)
        {
            if (string.IsNullOrEmpty(folder)) return false;
            foreach (string file in new[] { Model, Tokens, Libraries[0], Libraries[1] })
                if (!File.Exists(Path.Combine(folder, file))) return false;
            return true;
        }

        // ---------- the library ----------

        [DllImport("kernel32", CharSet = CharSet.Unicode, SetLastError = true)] static extern IntPtr LoadLibraryExW(string path, IntPtr none, uint flags);
        [DllImport("kernel32", CharSet = CharSet.Ansi, ExactSpelling = true)] static extern IntPtr GetProcAddress(IntPtr library, string name);
        [DllImport("kernel32", CharSet = CharSet.Unicode)] static extern uint GetShortPathNameW(string path, StringBuilder into, uint size);
        [DllImport("libdl.so.2")] static extern IntPtr dlopen(string path, int flags);
        [DllImport("libdl.so.2")] static extern IntPtr dlsym(IntPtr library, string name);

        [UnmanagedFunctionPointer(CallingConvention.Cdecl)] delegate IntPtr GivePointer();
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)] delegate IntPtr PointerToPointer(IntPtr a);
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)] delegate void Take(IntPtr a);
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)] delegate void TakeTwo(IntPtr a, IntPtr b);
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)] delegate void TakeSound(IntPtr stream, int rate, float[] samples, int count);

        PointerToPointer createRecognizer, createStream, getResult;
        Take destroyRecognizer, destroyStream, destroyResult;
        TakeTwo decode;
        TakeSound accept;
        IntPtr recognizer;
        readonly List<IntPtr> texts = new List<IntPtr>();

        SpeechReader() { }

        // Where the settings we give stand in SherpaOnnxOfflineRecognizerConfig (measured from 2.0.4's c-api.h, the same on
        // every 64-bit system); all else stays 0, which the library reads as its own default.
        const int ConfigBytes = 640, SampleRate = 0, FeatureDim = 4, TokensPath = 104, Threads = 112, Provider = 120,
                  SenseModel = 160, SenseLanguage = 168, Decoding = 544, MaxPaths = 552;

        // About two seconds and 300 MB. `language`: "ko", "en", "zh", "ja", or "auto". Null and why when it cannot be.
        public static SpeechReader Open(string folder, string language, int threads, out string problem)
        {
            problem = "";
            if (IntPtr.Size != 8) { problem = "not a 64-bit game"; return null; }
            if (!Present(folder)) { problem = "files missing in " + folder; return null; }
            var reader = new SpeechReader();
            try
            {
                Load(Path.Combine(folder, Libraries[0]));
                IntPtr library = Load(Path.Combine(folder, Libraries[1]));
                string version = Text(Get<GivePointer>(library, "SherpaOnnxGetVersionStr")());
                if (version != Version) { problem = "sherpa-onnx " + version + " where " + Version + " is wanted"; return null; }
                reader.createRecognizer = Get<PointerToPointer>(library, "SherpaOnnxCreateOfflineRecognizer");
                reader.destroyRecognizer = Get<Take>(library, "SherpaOnnxDestroyOfflineRecognizer");
                reader.createStream = Get<PointerToPointer>(library, "SherpaOnnxCreateOfflineStream");
                reader.destroyStream = Get<Take>(library, "SherpaOnnxDestroyOfflineStream");
                reader.accept = Get<TakeSound>(library, "SherpaOnnxAcceptWaveformOffline");
                reader.decode = Get<TakeTwo>(library, "SherpaOnnxDecodeOfflineStream");
                reader.getResult = Get<PointerToPointer>(library, "SherpaOnnxGetOfflineStreamResult");
                reader.destroyResult = Get<Take>(library, "SherpaOnnxDestroyOfflineRecognizerResult");

                IntPtr config = Marshal.AllocHGlobal(ConfigBytes);
                try
                {
                    for (int i = 0; i < ConfigBytes; i += 8) Marshal.WriteInt64(config, i, 0);
                    Marshal.WriteInt32(config, SampleRate, 16000);
                    Marshal.WriteInt32(config, FeatureDim, 80);
                    Marshal.WriteIntPtr(config, TokensPath, reader.Give(Plain(Path.Combine(folder, Tokens))));
                    Marshal.WriteInt32(config, Threads, Math.Max(1, threads));
                    Marshal.WriteIntPtr(config, Provider, reader.Give("cpu"));
                    Marshal.WriteIntPtr(config, SenseModel, reader.Give(Plain(Path.Combine(folder, Model))));
                    Marshal.WriteIntPtr(config, SenseLanguage, reader.Give(language));
                    Marshal.WriteIntPtr(config, Decoding, reader.Give("greedy_search"));
                    Marshal.WriteInt32(config, MaxPaths, 4);
                    reader.recognizer = reader.createRecognizer(config);
                }
                finally { Marshal.FreeHGlobal(config); }
                if (reader.recognizer != IntPtr.Zero) return reader;
                problem = "the recogniser did not start";
            }
            catch (Exception e) { problem = e.GetType().Name + ": " + e.Message; }
            reader.Dispose();
            return null;
        }

        // Where these stand in SherpaOnnxOfflineRecognizerResult, the same way.
        const int ResultText = 0, ResultEvent = 64;

        // What is said in these samples (-1..1); "" when nothing is. `sound`: the model's own name for what it heard ("Speech",
        // "Laughter", "Breath", "Cough", ...); "" when it has none.
        public string Read(float[] samples, int count, int rate, out string sound)
        {
            sound = "";
            if (recognizer == IntPtr.Zero || samples == null || count <= 0) return "";
            IntPtr stream = createStream(recognizer);
            if (stream == IntPtr.Zero) return "";
            try
            {
                accept(stream, rate, samples, Math.Min(count, samples.Length));
                decode(recognizer, stream);
                IntPtr result = getResult(stream);
                if (result == IntPtr.Zero) return "";
                try
                {
                    sound = Text(Marshal.ReadIntPtr(result, ResultEvent)).Trim('<', '|', '>');
                    if (sound == "Event_UNK") sound = "";
                    return Text(Marshal.ReadIntPtr(result, ResultText));
                }
                finally { destroyResult(result); }
            }
            finally { destroyStream(stream); }
        }

        public void Dispose()
        {
            if (recognizer != IntPtr.Zero) destroyRecognizer(recognizer);
            recognizer = IntPtr.Zero;
            foreach (var p in texts) Marshal.FreeHGlobal(p);
            texts.Clear();
        }

        static IntPtr Load(string path)
        {
            // LOAD_WITH_ALTERED_SEARCH_PATH: what it needs is looked for beside it first.
            IntPtr library = Windows ? LoadLibraryExW(path, IntPtr.Zero, 8) : dlopen(path, 0x102);
            if (library == IntPtr.Zero)
                throw new DllNotFoundException(Path.GetFileName(path) + (Windows ? " (" + Marshal.GetLastWin32Error() + ")" : ""));
            return library;
        }

        static T Get<T>(IntPtr library, string name) where T : Delegate
        {
            IntPtr at = Windows ? GetProcAddress(library, name) : dlsym(library, name);
            if (at == IntPtr.Zero) throw new EntryPointNotFoundException(name);
            return (T)Marshal.GetDelegateForFunctionPointer(at, typeof(T));
        }

        // The library opens files by the PC's own code page: a folder with Korean in its name goes by its short name.
        static string Plain(string path)
        {
            if (!Windows) return path;
            bool plain = true;
            foreach (char c in path) plain &= c < 128;
            if (plain) return path;
            var into = new StringBuilder(1024);
            uint n = GetShortPathNameW(path, into, (uint)into.Capacity);
            return n > 0 && n < into.Capacity ? into.ToString() : path;
        }

        IntPtr Give(string text)
        {
            var bytes = Encoding.UTF8.GetBytes(text ?? "");
            IntPtr p = Marshal.AllocHGlobal(bytes.Length + 1);
            Marshal.Copy(bytes, 0, p, bytes.Length);
            Marshal.WriteByte(p, bytes.Length, 0);
            texts.Add(p);
            return p;
        }

        static string Text(IntPtr p)
        {
            if (p == IntPtr.Zero) return "";
            int n = 0;
            while (n < 1 << 16 && Marshal.ReadByte(p, n) != 0) n++;
            var bytes = new byte[n];
            Marshal.Copy(p, bytes, 0, n);
            return Encoding.UTF8.GetString(bytes);
        }
    }
}
