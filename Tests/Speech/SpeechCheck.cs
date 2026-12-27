// R1193: does the speech recogniser of the bubbles start and read on this PC, without the game?
//   csc -out:SpeechCheck.exe Tests/Speech/SpeechCheck.cs Assets/Scripts/Core/Speech*.cs Assets/Scripts/Core/PieceVoice.cs Assets/Scripts/Core/ChessPieces.cs
//   mono SpeechCheck.exe <the Speech folder> <a 16-bit mono .wav> [...]
// On Windows run it with Unity's own Mono (Editor/Data/MonoBleedingEdge/bin/mono.exe), which is the player's runtime too.
using System;
using System.Diagnostics;
using System.IO;
using System.Text;
using System.Threading;
using ChessFight.Network;

static class SpeechCheck
{
    static int Main(string[] args)
    {
        try { Console.OutputEncoding = new UTF8Encoding(false); } catch { }
        if (args.Length < 2) { Console.WriteLine("SpeechCheck <Speech folder> <wav> [...]"); return 2; }
        var clock = Stopwatch.StartNew();
        var reader = SpeechReader.Open(args[0], "ko", 2, out string problem);
        if (reader == null) { Console.WriteLine("FAIL: " + problem); return 1; }
        Console.WriteLine("opened in " + clock.ElapsedMilliseconds + " ms");
        for (int i = 1; i < args.Length; i++)
        {
            var sound = Wav(args[i], out int rate);
            clock.Restart();
            string text = reader.Read(sound, sound.Length, rate, out string heard);
            Console.WriteLine(Path.GetFileName(args[i]) + ", " + ((double)sound.Length / rate).ToString("0.0") + " s, read in " + clock.ElapsedMilliseconds +
                              " ms: [" + text + "], " + heard + ", shown as [" + SpeechFilter.Cover(SpeechFilter.Tidy(text, "ko")) + "]");
        }
        reader.Dispose();

        // The game's way: 20 ms at a time as they are spoken, words coming while the talk goes on.
        var live = new SpeechToText(args[0]);
        live.Start();
        while (!live.Ready && live.Problem == "") Thread.Sleep(20);
        double time = 0;
        for (int i = 1; i < args.Length; i++)
        {
            var sound = Wav(args[i], out int rate);
            int n = rate / 50;
            var piece = new byte[n * 2];
            for (int at = 0; at < sound.Length + rate; at += n)
            {
                for (int k = 0; k < n; k++)
                {
                    short v = (short)((at + k < sound.Length ? sound[at + k] : 0f) * 32767);
                    piece[2 * k] = (byte)v; piece[2 * k + 1] = (byte)(v >> 8);
                }
                time += .02;
                if (at < sound.Length) live.Hear(piece, piece.Length, rate, 1f, true, time);
                live.Tick(time);
                while (live.Next(out var s))
                    Console.WriteLine(time.ToString("0.00") + " s, #" + s.Number + (s.Last ? " done " : " ") + (s.Shout ? "(loud) " : "") + (s.Cry != Cry.None ? s.Cry.ToString() : SpeechFilter.Cover(s.Text)));
                Thread.Sleep(18);
            }
        }
        live.Dispose();
        return 0;
    }

    static float[] Wav(string path, out int rate)
    {
        var b = File.ReadAllBytes(path);
        rate = BitConverter.ToInt32(b, 24);
        int at = 12;
        while (BitConverter.ToInt32(b, at) != 0x61746164) at += 8 + BitConverter.ToInt32(b, at + 4);
        int n = Math.Min(BitConverter.ToInt32(b, at + 4), b.Length - at - 8) / 2;
        var x = new float[n];
        for (int i = 0; i < n; i++) x[i] = BitConverter.ToInt16(b, at + 8 + 2 * i) / 32768f;
        return x;
    }
}
